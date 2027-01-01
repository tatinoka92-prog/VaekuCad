namespace Vk.Core.Rules;

using F = RuleField;

public static partial class RuleBook
{
    static IEnumerable<RuleItem> Build() =>
        GeneralRules().Concat(BarRules()).Concat(ColumnRules()).Concat(BeamRules()).Concat(WallRules()).Concat(SlabRules())
        .Concat(JoistRules()).Concat(FoundRules()).Concat(PileRules()).Concat(OtherRules()).Concat(SheetRules());

    static IEnumerable<RuleItem> GeneralRules()
    {
        yield return new()
        {
            Id = "RG-01", Group = General, Title = "Klasa e duktilitetit", Clause = "EC8 5.2.1",
            Text = "DCM është klasa e zakonshme e studios. DCH ngushton zonat kritike, hapat e stafave, νd dhe prerjen e nyjeve.",
            Fields = new[] { F.Pick("Class", "Klasa", ("DCM", "DCM"), ("DCH", "DCH")) },
        };
        yield return new()
        {
            Id = "RG-02", Group = General, Title = "Betoni", Clause = "EC8 5.4.1.1(1)P, 5.5.1.1(1)P",
            Text = "Elementet sizmike parësore: jo nën C16/20 në DCM, jo nën C20/25 në DCH. \"Nga projekti\" = çdo element me klasën e vet nga Revit-i, MIDAS-i ose plani; trau, muri dhe kati i soletës llogariten me klasën më të ulët të pjesëve të tyre. Një klasë e zgjedhur këtu vlen për gjithë projektin.",
            Fields = new[] { F.Pick("Concrete", "Klasa e betonit", Concretes) }, How = RuleHow.Checked,
            Shown = r => $"{r.Concrete ?? "nga projekti"}  (≥ {(Dch(r) ? "C20/25" : "C16/20")})",
            Bad = r => If(r.Concrete is not null && r.Fck < (Dch(r) ? 20 : 16), $"nën {(Dch(r) ? "C20/25" : "C16/20")}"),
            Model = (p, r) => One(string.Join(", ", ConcreteClass.Kinds(p.Info, p.Elements).Where(k => Eurocode.Fck(k.Class) < (Dch(r) ? 20 : 16)).Select(k => $"{k.Class} te {k.What}")) is { Length: > 0 } low ? low : null),
        };
        yield return new()
        {
            Id = "RG-03", Group = General, Title = "Çeliku", Clause = "EC8 5.4.1.1(3)P, 5.5.1.1(3)P",
            Text = "Në zonat kritike çelik i klasës B ose C (EC2 Aneksi C) në DCM, vetëm klasa C në DCH; shufra me brinjë. Me klasën B, μφ rritet 1.5 herë (5.2.3.4(4)). DCH kërkon edhe që rrjedhshmëria e vërtetë fyk,0.95 të mos e kalojë 1.25·fyk: shihet te certifikata.",
            Fields = new[] { F.Pick("Steel", "Klasa e çelikut", ("nga projekti", null), ("B500C", "B500C"), ("B500B", "B500B"), ("B500A", "B500A"), ("B450C", "B450C"), ("B400C", "B400C")) },
            How = RuleHow.Checked,
            Bad = SteelBad, Model = (_, r) => One(SteelBad(r)),
        };
        yield return new()
        {
            Id = "RG-04", Group = General, Title = "Koeficientët e materialeve", Clause = "EC2 2.4.2.4, 3.1.6(1)P",
            Text = "γc = 1.5 dhe γs = 1.15. αcc = 1.0 është vlera e rekomanduar; disa anekse kombëtare e marrin 0.85.",
            Fields = new[] { F.N("AlphaCc", "αcc", "", 0.8, 1.0) },
            Shown = r => $"fcd = {Num.F(r.AlphaCc)}·fck/1.5, fyd = fyk/1.15",
        };
        yield return new()
        {
            Id = "RG-05", Group = General, Title = "Shtresa mbrojtëse", Clause = "EC2 4.4.1",
            Text = "cnom = cmin + 10 mm; cmin = max(Ø i shufrës; vlera sipas klasës së mjedisit; 10 mm). Programi e merr nga modeli për çdo lloj elementi dhe e mat deri te stafa.",
            Shown = _ => "nga modeli", How = RuleHow.Manual,
        };
        yield return new()
        {
            Id = "RG-06", Group = General, Title = "Duktiliteti i kurbaturës μφ", Clause = "EC8 5.2.3.4(3)",
            Text = "μφ = 2q0 − 1 kur T1 ≥ TC, përndryshe 1 + 2(q0 − 1)·TC/T1. q0 = 0 → korniza shumëkatëshe: 3.9 në DCM, 5.85 në DCH. T1 = 0 → T1 ≥ TC.",
            Fields = new[] { F.N("Q0", "q0", "", 0, 8), F.N("T1", "T1", "s", 0, 6), F.N("Tc", "TC", "s", 0.1, 2) },
            Shown = r => $"μφ = {Num.F(r.MuPhi, "0.0")}",
        };
        yield return new()
        {
            Id = "RG-07", Group = General, Title = "Sizmiciteti i vendit", Clause = "EC8 3.2.1, tab. 3.2",
            Text = "ag/g në tokën A dhe lloji i tokës; përdoren për forcën e trarëve lidhës të themeleve dhe, bashkë me q dhe γI, për spektrin e projektimit që shkon te MIDAS. TB, TC dhe TD merren nga tabela 3.2 sipas tokës, ose nga studimi sizmologjik i sheshit kur jepen.",
            Fields = new[] { F.N("SeismicAg", "ag/g", "", 0, 0.6), F.Pick("GroundType", "Toka", ("A", "A"), ("B", "B"), ("C", "C"), ("D", "D"), ("E", "E")), F.N("SpectrumQ", "Sjellja q", "", 1, 6), F.N("ImportanceI", "Rëndësia γI", "", 0.8, 1.4),
                F.N("SpectrumTB", "TB (0 = sipas tokës)", "s", 0, 1), F.N("SpectrumTC", "TC (0 = sipas tokës)", "s", 0, 3), F.N("SpectrumTD", "TD (0 = sipas tokës)", "s", 0, 6) },
            Shown = r => $"ag = {Num.F(r.SeismicAg, "0.###")}g, toka {r.GroundType}, S = {Num.F(r.SoilS)}, q = {Num.F(r.SpectrumQ, "0.0")}, γI = {Num.F(r.ImportanceI, "0.0")}, TC = {Num.F(r.Corners.TC)} s",
        };
        yield return new()
        {
            Id = "RG-11", Group = General, Title = "Hekuri i Revit-it", Clause = "",
            Text = "Programi e bën armimin e çdo elementi nga e para, sipas këtyre rregullave; hekuri që është modeluar në Revit nuk merret parasysh. Me \"Mbahet\" ai mbetet siç është dhe programi vetëm e kontrollon.",
            Fields = new[] { F.Flag("RevitRebar", "Mbahet") }, How = RuleHow.Applied, Shown = r => r.RevitRebar ? "mbahet dhe kontrollohet" : "nuk merret: armimi i ri nga programi",
        };
        yield return new()
        {
            Id = "RG-09", Group = General, Title = "Bora dhe era", Clause = "EN 1991-1-3, EN 1991-1-4",
            Text = "Bora mbi çati (μ·sk) dhe shpejtësia bazë e erës me terrenin e vendit, për modelin që shkon te MIDAS. Vlerat varen nga vendi: kontrolloji me aneksin kombëtar.",
            How = RuleHow.Applied, Fields = new[] { F.N("SnowS", "Bora mbi çati", "kN/m²", 0, 10), F.N("WindVb", "Era vb", "m/s", 0, 50), F.Pick("WindTerrain", "Terreni", ("0", "0"), ("I", "I"), ("II", "II"), ("III", "III"), ("IV", "IV")) },
            Shown = r => $"bora {Num.F(r.SnowS, "0.0")} kN/m², vb = {Num.F(r.WindVb, "0")} m/s, terreni {r.WindTerrain}",
        };
        yield return new()
        {
            Id = "RG-10", Group = General, Title = "Zhvendosja e katit", Clause = "EC8 4.4.3.2(1), 4.3.4",
            Text = "Zhvendosja e çdo kati nga tërmeti: dr = q·de, ν·dr ≤ kufiri·h. Kufiri: 0.005 me mure mbushëse të brishta (tullë), 0.0075 me mure duktile, 0.010 kur muret nuk e pengojnë strukturën. ν = 0.5 për γI ≤ 1.1, 0.4 për objekte më të rëndësishme.",
            How = RuleHow.Applied, Fields = new[] { F.N("DriftLimit", "Kufiri ν·dr/h", "", 0.002, 0.02) }, Shown = r => $"ν·dr ≤ {Num.F(100 * r.DriftLimit)}% e lartësisë së katit",
        };
        yield return new()
        {
            Id = "RG-08", Group = General, Title = "Lidhjet analitike", Clause = "EC8 5.4.1.2.1(2), praktikë VAEKU",
            Text = "Kolona e ka nyjen në mes. Trau ose muri i vizatuar te cepi a te faqja e saj lidhet vetë: deri kaq larg aksi çohet te nyja, mbi këtë vihet lidhje e ngurtë sa zhvendosja. Trau mbahet brenda bc/4 nga aksi i kolonës; plani e shënon me të kuqe kur e kalon. Te MIDAS soletat dhe muret shkojnë si pllaka me këtë rrjetë, me ngurtësi të plasaritur (EC8 4.3.1(7)). Te travetat në një drejtim shtresa mbi blloqe shkon si pllakë pa peshë dhe pa ngarkesë: i lidh trarët dhe muret në plan (diafragma, EC8 5.10), ngarkesat mbeten te trarët. Nën 7 cm shih edhe RV-02.",
            How = RuleHow.Applied, Fields = new[] { F.N("AnalyticMerge", "Bashko deri", "mm", 0, 200), F.N("AnalyticAsk", "Pyet mua deri", "mm", 0, 1500), F.N("MeshStep", "Rrjeta e pllakave", "mm", 250, 1500), F.N("CrackedE", "Ngurtësia e plasaritur", "", 0.1, 1), F.Flag("JoistDiaphragm", "Shtresa e travetave si diafragmë") }, Shown = r => $"≤ {Cm(r.AnalyticMerge)} te nyja, mbi të e ngurtë; rrjeta {Cm(r.MeshStep)} cm; {Num.F(r.CrackedE)}·E{(r.JoistDiaphragm ? "" : "; travetat pa diafragmë")}",
        };
    }

    static string? SteelBad(Urim r) => r.Steel is null ? null
        : If(r.Steel.Trim().EndsWith("A", StringComparison.OrdinalIgnoreCase), "klasa A nuk lejohet në zonat kritike") ?? If(Dch(r) && r.SteelClassB, "DCH kërkon klasën C");
    /// <summary>Rregull i gjithë projektit (materiali), jo i një elementi.</summary>
    static RuleResult One(string? bad) => new(1, bad is null ? Array.Empty<RuleFail>() : new[] { new RuleFail(Cat.Other, "Projekti", "", bad) });

    static IEnumerable<RuleItem> BarRules()
    {
        yield return new()
        {
            Id = "RH-01", Group = Bars, Title = "Lidhja me betonin fbd", Clause = "EC2 8.4.2(2)",
            Text = "fbd = 2.25·η1·η2·fctd. η1 = 0.7 për shufrat sipër në elemente me h > 25 cm, 1.0 për të tjerat.",
            Shown = r => $"{Num.F(Eurocode.Fbd(r.Fck, 16), "0.0")} MPa (sipër {Num.F(Eurocode.Fbd(r.Fck, 16, false), "0.0")})", Models = new[] { "HE-01" },
        };
        yield return new()
        {
            Id = "RH-02", Group = Bars, Title = "Ankorimi lbd", Clause = "EC2 8.4.3, 8.4.4", How = RuleHow.Checked,
            Text = "lbd = α1·(Ø/4)·(fyd/fbd) ≥ max(0.3·lb,rqd; 10Ø; 10 cm). Me kthesë α1 = 0.7 kur mbulesa anash është > 3Ø.",
            Shown = r => string.Join(" · ", new[] { 12, 16, 20 }.Select(d => $"Ø{d} {Num.Cm(Num.Up(Eurocode.Anchorage(d, r.Fck, r.Fyk, false), r.LengthStep))}")) + " cm (drejt)",
            Models = new[] { "HE-01", "TH-01" }, Checks = new[] { "Ankorimi", "Ankerat" },
        };
        yield return new()
        {
            Id = "RH-03", Group = Bars, Title = "Mbivendosja l0", Clause = "EC2 8.7.3", How = RuleHow.Checked,
            Text = "l0 = α6·lb,rqd ≥ max(0.3·α6·lb,rqd; 15Ø; 20 cm). α6 = 1.5 kur të gjitha shufrat mbivendosen në një prerje, si te kolonat dhe muret kat për kat. Faktor > 0 = gjatësi fikse ×Ø.",
            Fields = new[] { F.N("LapAlpha6", "α6", "", 1.0, 1.5), F.N("LapFactor", "Faktor fiks ×Ø (0 = sipas EC2)", "Ø", 0, 80) },
            Shown = r => string.Join(" · ", new[] { 16, 18, 20 }.Select(d => $"Ø{d} {Num.Cm(r.Lap(d))}")) + " cm",
            Bad = r => If(r.LapFactor > 0 && r.LapFactor * 20 < Eurocode.Lap(20, r.Fck, r.Fyk, 1.5) - 1, $"{Num.F(r.LapFactor)}Ø < {Num.F(Math.Ceiling(Eurocode.Lap(20, r.Fck, r.Fyk, 1.5) / 20))}Ø të EC2")
                    ?? If(r.LapFactor <= 0 && r.LapAlpha6 < 1.5, "α6 < 1.5 vlen vetëm kur mbivendosen ≤ 50% e shufrave në një prerje"),
            Models = new[] { "HE-03" }, Checks = new[] { "Mbivendosja" },
        };
        yield return new()
        {
            Id = "RH-04", Group = Bars, Title = "Ku bëhet mbivendosja", Clause = "EC2 8.7.2",
            Text = "Larg zonave me moment të madh; hapësira ndërmjet dy shufrave që mbivendosen ≤ 4Ø dhe ≤ 5 cm; dy mbivendosje fqinje ≥ 2Ø dhe ≥ 2 cm larg njëra-tjetrës.",
            Shown = _ => "≤ 4Ø, ≤ 5 cm", How = RuleHow.Manual, Models = new[] { "HE-03" },
        };
        yield return new()
        {
            Id = "RH-05", Group = Bars, Title = "Kthesa e hekurit (mandrina)", Clause = "EC2 8.3, tab. 8.1N",
            Text = "Diametri i brendshëm i kthesës: 4Ø deri te Ø16, 7Ø mbi Ø16. Skicat dhe gjatësitë e prerjes i ndjekin këto kthesa.",
            Shown = _ => "4Ø (≤ Ø16), 7Ø (> Ø16)", Models = new[] { "HE-06" },
        };
        yield return new()
        {
            Id = "RH-06", Group = Bars, Title = "Hapësira e lirë ndërmjet shufrave", Clause = "EC2 8.2(2)", How = RuleHow.Checked,
            Text = "≥ max(Ø; dg + 5 mm; 20 mm), ku dg është kokrriza më e madhe e agregatit (20 mm → 25 mm).",
            Fields = new[] { F.Cm("MinClearSpacing", "Hapësira e lirë", 2, 10) },
            Shown = r => $"≥ max(Ø; {Cm(r.MinClearSpacing)})",
            Bad = r => If(r.MinClearSpacing < 25, "nën dg + 5 mm për agregat 20 mm"), Checks = new[] { "Hapësira e lirë" },
        };
        yield return new()
        {
            Id = "RH-07", Group = Bars, Title = "Grepi i stafës 135°", Clause = "EC8 5.6.1(2)P",
            Text = "Stafat e zonave sizmike mbyllen me grepa 135° dhe krah ≥ 10Ø të stafës pas kthesës.",
            Fields = new[] { F.N("StirrupHookFactor", "Krahu", "Ø", 5, 20), F.Cm("StirrupHookMin", "Krahu më i shkurtër", 5, 20) },
            Shown = r => $"135°, {Num.F(r.StirrupHookFactor)}Ø (Ø{r.StirrupDia}: {Cm(r.StirrupHook(r.StirrupDia))})",
            Bad = r => If(r.StirrupHookFactor < 10, "krahu < 10Ø"), Models = new[] { "HE-02" },
        };
        yield return new()
        {
            Id = "RH-08", Group = Bars, Title = "Vetëm stafa të mbyllura",
            Text = "Stafat janë të mbyllura. Ku duhen lidhur vetëm dy shufra përballë, stafa e mbyllur e ngushtë nuk përkulet dot dhe bëhet C me grepa 135° në të dy skajet. Pa lidhëse S.",
            Shown = _ => "të mbyllura; dy shufra: C", Models = new[] { "KS-02", "KS-05" },
        };
        yield return new()
        {
            Id = "RH-09", Group = Bars, Title = "Shufra në treg", How = RuleHow.Checked,
            Text = "Shufrat vijnë 12 m. Asnjë pozicion nuk del më i gjatë dhe lista e prerjes ul firon. Rrjetat e gjata (pllaka e themelit, soletat) kanë në mes shufra të plota: pritet vetëm e para dhe e fundit e çdo rreshti.",
            Fields = new[] { F.Metre("StockLength", "Shufra e tregut", 6, 18), F.Metre("MaxBarLength", "Pozicioni më i gjatë", 3, 18) },
            Shown = r => $"≤ {Num.F(r.MaxBarLength / 1000)} m",
            Bad = r => If(r.MaxBarLength > r.StockLength, "pozicioni më i gjatë se shufra e tregut"),
            Models = new[] { "HE-07" }, Checks = new[] { "Gjatësia e shufrës", "Gjatësia e copave" },
        };
        yield return new()
        {
            Id = "RH-10", Group = Bars, Title = "Gjatësi me numra fiks",
            Text = "Çdo shufër dhe stafë del shumëfish i hapit (420, 425, 430 cm). Tepria shkon te mbivendosja, këmba ose grepi, kurrë në minus.",
            Fields = new[] { F.Cm("LengthStep", "Hapi i gjatësive", 1, 25) }, Models = new[] { "HE-06" },
        };
        yield return new()
        {
            Id = "RH-11", Group = Bars, Title = "Hapat e stafave me numra fiks",
            Text = "Hapat e llogaritur rrumbullakosen poshtë me këtë hap: 7.5, 10, 12.5, 15 cm…",
            Fields = new[] { F.Cm("SpacingStep", "Hapi i hapave", 0.5, 5) },
        };
        yield return new()
        {
            Id = "RH-12", Group = Bars, Title = "Pa saldim në zonat kritike", Clause = "EC8 5.6.3(1)P",
            Text = "Shufrat nuk bashkohen me saldim brenda zonave kritike. Mbivendosja ose bashkuesit mekanikë të provuar lejohen.",
            Shown = _ => "nuk lejohet", How = RuleHow.Manual, Models = new[] { "NJ-01" },
        };
    }

    static IEnumerable<RuleItem> ColumnRules()
    {
        RuleItem K(string id, string title, string text, string clause, Func<Urim, string>? shown, RuleHow how = RuleHow.Applied, F[]? fields = null,
                   Func<Urim, string?>? bad = null, string[]? models = null, string[]? checks = null, Func<VkProject, Urim, RuleResult>? model = null) => new()
        {
            Id = id, Group = Columns, Title = title, Text = text, Clause = clause, Shown = shown, How = how, Fields = fields ?? Array.Empty<F>(), Bad = bad,
            Models = models ?? Array.Empty<string>(), In = Cat.Column, Checks = checks ?? Array.Empty<string>(), Model = model,
        };
        yield return K("RK-01", "Përmasat e kolonës", "h ≤ 4b; më e zgjatur është mur. Në DCM përmasa ≥ 1/10 e largësisë deri te pika ku momenti ndërron shenjë (≈ lartësia e lirë / 20), përveç kur θ ≤ 0.1; në DCH ≥ 25 cm.",
            "EC2 9.5.1(1), EC8 5.4.1.2.2, 5.5.1.2.2", r => Dch(r) ? "h ≤ 4b, b ≥ 25 cm" : "h ≤ 4b, b ≥ lcl/20", RuleHow.Checked,
            model: (p, r) => Look(p.Of(Cat.Column).Where(e => e.B > 0 && e.H > 0 && e.Profile is null), e =>
            {
                double b = Math.Min(e.B, e.H), h = Math.Max(e.B, e.H), l = Math.Abs(e.P2.Z - e.P1.Z);
                return h > 4 * b + 1 ? $"{Num.Cm(b)}×{Num.Cm(h)}, h > 4b (mur)" : Dch(r) && b < 249 ? $"b = {Num.Cm(b)} cm < 25" : b < l / 20 - 1 ? $"b = {Num.Cm(b)} cm < lcl/20" : null;
            }));
        yield return K("RK-02", "Përqindja e hekurit gjatësor", "ρ = As/Ac ndërmjet 1% dhe 4%; prerjet simetrike armohen simetrikisht.", "EC8 5.4.3.2.2(1)P",
            r => $"{Pc(r.RhoMinColumn)} – {Pc(r.RhoMaxColumn)}", RuleHow.Checked, new[] { F.Pct("RhoMinColumn", "ρ më i vogël", 0.2, 4), F.Pct("RhoMaxColumn", "ρ më i madh", 1, 8) },
            r => If(r.RhoMinColumn < 0.01, "ρ min < 1%") ?? If(r.RhoMaxColumn > 0.04, "ρ max > 4%") ?? If(r.RhoMinColumn >= r.RhoMaxColumn, "ρ min ≥ ρ max"), new[] { "KS-01" }, new[] { "ρ = As / Ac", "Hekuri gjatësor" });
        yield return K("RK-03", "Diametrat e shufrave", "Pak diametra: seti kryesor, dhe seti rezervë vetëm kur seksioni nuk del me të. EC2 kërkon ≥ Ø8.", "EC2 9.5.2(1)", null, RuleHow.Applied,
            new[] { F.Dia("ColumnDia", "Kryesorët"), F.Dia("ColumnDiaExtra", "Rezervë") }, r => If(r.ColumnDia.Concat(r.ColumnDiaExtra).Any(d => d < 8), "nën Ø8"));
        yield return K("RK-04", "Shufra në çdo faqe", "Të paktën një shufër ndërmjet dy qosheve në çdo faqe, pra ≥ 3 për faqe: mban nyjen tra–kolonë.", "EC8 5.4.3.2.2(2)P", r => $"≥ {r.MinBarsPerFace}",
            RuleHow.Checked, new[] { F.N("MinBarsPerFace", "Shufra për faqe", "copë", 2, 8) }, r => If(r.MinBarsPerFace < 3, "nën 3 për faqe"), new[] { "KS-02" }, new[] { "Shufra në çdo faqe" });
        yield return K("RK-05", "Shufër në çdo qoshe", "Poligonet, L, T dhe kryqi: një shufër në çdo qoshe. Kolona rrethore: ≥ 4 sipas EC2, ≥ 6 në praktikë.", "EC2 9.5.2(4)", _ => "1 për qoshe; rreth ≥ 6",
            RuleHow.Checked, models: new[] { "KS-08", "KS-06" }, checks: new[] { "Shufër në çdo qoshe", "Numri i shufrave (prerje rrethore)" });
        yield return K("RK-06", "Largësia e shufrave të mbajtura", "Shufrat që mban qoshja e stafës: ≤ 20 cm në DCM, ≤ 15 cm në DCH.", "EC8 5.4.3.2.2(11)b, 5.5.3.2.2(12)c", r => $"≤ {Cm(r.MaxRestrained)}",
            RuleHow.Checked, new[] { F.Cm("ColumnBarMaxSpacing", "Kufiri i studios", 10, 40) },
            r => If(r.ColumnBarMaxSpacing > Eurocode.MaxRestrainedDistance(r.Class) + 0.1, $"vlen kufiri i EC8: {Cm(Eurocode.MaxRestrainedDistance(r.Class))}"), new[] { "KS-02", "KS-04" }, new[] { "Largësia e shufrave të mbajtura" });
        yield return K("RK-07", "Shufrat e pambajtura", "Asnjë shufër e zonës së shtypur më larg se 15 cm nga një shufër e mbajtur.", "EC2 9.5.3(6)", _ => "≤ 15 cm", RuleHow.Checked, models: new[] { "KS-02" }, checks: new[] { "Shufrat e lira" });
        yield return K("RK-08", "Ø i stafës", "≥ max(6 mm; ¼ e shufrës më të trashë); në DCH ≥ 0.4·Ø·√(fyd,l/fyd,w).", "EC2 9.5.3(1), EC8 5.5.3.2.2(12)a", r => $"Ø{r.StirrupDia}",
            RuleHow.Checked, new[] { F.Dia("StirrupDia", "Ø i stafave (kolona, trarë, mure)") },
            r => If(r.StirrupDia < 6 || r.StirrupDia < r.ColumnDia.Concat(r.ColumnDiaExtra).DefaultIfEmpty(0).Max() / 4.0, $"nën ¼ e Ø{r.ColumnDia.Concat(r.ColumnDiaExtra).Max()}"), new[] { "KS-01" }, new[] { "Ø i stafës" });
        yield return K("RK-09", "Zona kritike lcr", "Në të dy skajet e katit. DCM: max(hc; lcl/6; 45 cm). DCH: max(1.5·hc; lcl/6; 60 cm). Kur lcl/hc < 3, gjithë kolona është zonë kritike. Në DCH, te dy katet e poshtme stafat vazhdojnë edhe gjysmë zone më tej.", "EC8 5.4.3.2.2(4), (5)P, 5.5.3.2.2(4), (13)P",
            r => Dch(r) ? "max(1.5hc; lcl/6; 60)" : "max(hc; lcl/6; 45)", models: new[] { "KS-02" });
        yield return K("RK-10", "Hapi i stafave në zonën kritike", "DCM: min(b0/2; 17.5 cm; 8Ø). DCH: min(b0/3; 12.5 cm; 6Ø). b0 është bërthama deri te mesi i stafës (në DCH deri te faqja e brendshme), Ø shufra gjatësore më e hollë.", "EC8 5.4.3.2.2(11)a, 5.5.3.2.2(12)b",
            r => Dch(r) ? "min(b0/3; 12.5; 6Ø)" : "min(b0/2; 17.5; 8Ø)", RuleHow.Checked, new[] { F.Cm("StirrupCritMax", "Kufiri i studios", 5, 30) },
            r => If(r.StirrupCritMax > (Dch(r) ? 125 : 175) + 0.1, $"vlen kufiri i EC8: {(Dch(r) ? "12.5" : "17.5")} cm"), new[] { "KS-02" }, new[] { "Hapi i stafave në zonën kritike" });
        yield return K("RK-11", "Hapi i stafave në mes", "min(20Ø; b; 40 cm), dhe jo më shumë se kufiri i studios.", "EC2 9.5.3(3)", r => $"≤ {Cm(r.StirrupNormalMax)}", RuleHow.Checked, new[] { F.Cm("StirrupNormalMax", "Kufiri i studios", 5, 40) },
            models: new[] { "KS-02" }, checks: new[] { "Hapi i stafave jashtë zonës kritike" });
        yield return K("RK-12", "Stafat te mbivendosja", "Në gjithë gjatësinë l0: hapi ≤ min(h/4; 10 cm), një degë Ast ≥ s·Ø/50, dhe 0.6 e hapit të EC2 kur Ø > 14.", "EC8 5.6.3(3)P, (4), EC2 9.5.3(4)", _ => "≤ min(h/4; 10 cm)",
            RuleHow.Checked, models: new[] { "HE-03", "KS-02" }, checks: new[] { "Hapi i stafave në mbivendosje", "Stafa në mbivendosje" });
        yield return K("RK-13", "Stafa e parë", "Kaq larg soletës ose themelit.", "", r => Cm(r.FirstStirrup), RuleHow.Applied, new[] { F.Cm("FirstStirrup", "Nga soleta", 2, 10) }, r => If(r.FirstStirrup > 50, "te trarët EC8 kërkon ≤ 5 cm"));
        yield return K("RK-14", "Stafat në nyje", "Stafat e zonës kritike vazhdojnë nëpër nyje. Kur trarët hyjnë nga të 4 anët dhe janë të gjerë ≥ ¾ e faqes së kolonës, hapi mund të dyfishohet, deri në 15 cm. Të paktën një shufër e ndërmjetme në çdo anë të nyjes.", "EC8 5.4.3.3(1)–(3)P, 5.5.3.3", _ => "si zona kritike",
            RuleHow.Checked, models: new[] { "NY-01" }, checks: new[] { "Stafat në nyjen", "Prerja e nyjes", "Ash në nyjen" });
        yield return K("RK-15", "Ngujimi i bërthamës", "Te baza: α·ωwd ≥ 30·μφ·νd·εsy,d·bc/b0 − 0.035 dhe ωwd ≥ 0.08. Në DCH ωwd ≥ 0.12 te baza dhe ≥ 0.08 në zonat kritike sipër saj.", "EC8 5.4.3.2.2(8), (9), 5.5.3.2.2(9), (10)", r => $"ωwd ≥ {Num.F(ColumnDesign.OmegaMin(r.Class))}",
            RuleHow.Checked, models: new[] { "KS-02", "KS-07" }, checks: new[] { "ωwd", "α·ωwd" });
        yield return K("RK-16", "Forca normale νd", "νd = NEd/(Ac·fcd) nga kombinimet sizmike: ≤ 0.65 në DCM, ≤ 0.55 në DCH. Kur del më e madhe, rritet seksioni ose betoni.", "EC8 5.4.3.2.1(3)P, 5.5.3.2.1(3)P",
            r => $"≤ {Num.F(Eurocode.NuMax(r.Class))}", RuleHow.Checked, checks: new[] { "νd" });
        yield return K("RK-17", "Kolonë e fortë, tra i dobët", "ΣMRc ≥ 1.3·ΣMRb në çdo nyje, në të dy drejtimet; jo te kati i fundit. Te MRb hyn edhe hekuri sipër i soletës brenda beff (bc, + 2·hf në çdo anë te nyja e brendshme dhe kur ka tra tërthor): ai i modelit, përndryshe më i pakti i rregullave të soletave.", "EC8 4.4.2.3(4)–(6), 5.2.3.3(3)", r => r.StrongColumn ? "≥ 1.3" : "nuk kontrollohet", RuleHow.Checked,
            new[] { F.Flag("StrongColumn", "Kontrollohet"), F.Flag("SlabInMRb", "Numërohet hekuri i soletës brenda beff") }, r => If(!r.StrongColumn, "kontrolli është i fikur") ?? If(!r.SlabInMRb, "EC8 5.2.3.3(3): hekuri i soletës brenda beff duhet numëruar"), checks: new[] { "Kolonë e fortë" });
        yield return K("RK-18", "Prerja nga kapaciteti", "VEd = γRd·ΣMRc/lcl me γRd = 1.1 (DCM) ose 1.3 (DCH); stafat mbajnë këtë forcë.", "EC8 5.4.2.3(1)P, (2), 5.5.2.2(3)", r => $"γRd = {Num.F(r.GammaRdShear)}", RuleHow.Checked, checks: new[] { "Prerja nga kapaciteti", "Prerja në mes të katit", "Prerja nga analiza" });
        yield return K("RK-19", "Kthesa kur kolona hollohet", "Shufrat kthehen 1:6 brenda nyjes kur faqja hyn deri 7.5 cm; më shumë, mbyllen në nyje dhe kati sipër merr ankera. Për pjerrësi mbi 1:12 stafat mbajnë forcën anësore.", "EC2 9.5.3(5)", r => $"1:{Num.F(r.CrankSlope)}",
            RuleHow.Checked, new[] { F.N("CrankSlope", "Pjerrësia 1:n", "", 4, 15), F.Cm("CrankBelowFloor", "Mbaron nën soletë", 0, 30) }, models: new[] { "HE-04" }, checks: new[] { "Kthesa e shufrave" });
        yield return K("RK-20", "Shufrat kat për kat", "Çdo shufër del l0 mbi soletë dhe aty fillon shufra e katit tjetër. Ø nuk rritet nga poshtë lart, as ku ndryshon seksioni: te këmba e katit kalojnë vetëm shufrat e katit poshtë. \"Po\" = mënyra e Objektit D: dy grupe të zhvendosura, me mbivendosje në mes të katit.", "", r => r.ColumnVertStagger ? "grupe të zhvendosura" : "l0 mbi çdo soletë",
            RuleHow.Applied, new[] { F.Flag("ColumnVertStagger", "Grupe të zhvendosura") }, models: new[] { "HE-03" });
        yield return K("RK-21", "Këmba në themel dhe kthimi në majë", "max(15Ø; vlera këtu), i kontrolluar me lbd. Kur nyja është e cekët ose kolona tërhiqet nga tërmeti (+50%), zgjatet vetë, brenda betonit. Asnjë skaj shufre nuk mbetet i lirë.", "EC2 8.4.4", r => $"≥ {Cm(r.FootMin)} / {Cm(r.TopHookMin)}", RuleHow.Checked,
            new[] { F.Cm("FootMin", "Këmba", 10, 100), F.Cm("TopHookMin", "Kthimi në majë", 10, 100) }, models: new[] { "TH-01" }, checks: new[] { "Ankorimi në themel", "Kolona nis mbi murin", "Fitilat te themeli", "Fitilat: mbivendosja mbi themel", "Ankorimi në majë" });
        yield return K("RK-22", "Hollësia dhe rendi i dytë", "l0 = faktori × lartësia e lirë; kolona me majë të lirë (asnjë tra, soletë a kolonë sipër) si konsol, l0 = 2·l. Kur λ > 20·A·B·C/√n shtohet M2 me lakimin nominal; lartësia e punës d = h/2 + is, me is nga gjithë shufrat. Kornizë e lëvizshme: C = 0.7.", "EC2 5.8.3, 5.8.8", r => $"l0 = {Num.F(r.ColumnL0Factor)}·l, φef = {Num.F(r.ColumnPhiEf)}",
            RuleHow.Checked, new[] { F.N("ColumnL0Factor", "l0 / l", "", 0.5, 3), F.N("ColumnPhiEf", "φef", "", 0, 4), F.Flag("ColumnSway", "Kornizë e lëvizshme") },
            r => If(r.ColumnSway && r.ColumnL0Factor <= 1, "kornizë e lëvizshme: l0 > l"), checks: new[] { "Hollësia" });
        yield return K("RK-23", "Kolona rrethore", "Rrathë të mbyllur me mbivendosje dhe grepa 135°, ose spirale e vazhdueshme me 1.5 spira të sheshta në skaje.", "EC8 5.4.3.2.2(8), EC2 8.5", r => r.Spiral ? "spirale" : "rrathë të mbyllur", RuleHow.Checked,
            new[] { F.Flag("Spiral", "Spirale"), F.N("SpiralEndTurns", "Spira të sheshta në skaj", "", 1, 3) }, models: new[] { "KS-06", "KS-07" }, checks: new[] { "Spirale" });
        yield return K("RK-24", "Kapiteli", "Shufra të pjerrëta të ankoruara në kolonë dhe stafa me përmasa që ndryshojnë.", "", r => $"Ø{r.CapitalDia}/{Num.F(r.CapitalBarSpacing / 10)}, stafa çdo {Cm(r.CapitalHoopSpacing)}", RuleHow.Checked,
            new[] { F.Dia("CapitalDia", "Shufrat"), F.Cm("CapitalBarSpacing", "Hapi i shufrave", 10, 30), F.Cm("CapitalHoopSpacing", "Hapi i stafave", 5, 30) }, models: new[] { "KS-15" }, checks: new[] { "Armimi i kapitelit" });
        yield return K("RK-25", "Kolonat çelik–beton", "Klasa e profilit kur modeli nuk e jep dhe γM0. ρs 0.3% – 6%, δ 0.2 – 0.9, mbulimi i fllanxhës ≥ max(4 cm; b/6). Me forcat e analizës: MEd me rendin e dytë ≤ αM·Mpl,N,Rd në çdo drejtim dhe shuma e të dyjave ≤ 1.", "EN 1994-1-1 6.7", r => $"{r.ProfileSteel}, γM0 = {Num.F(r.GammaM0)}", RuleHow.Checked,
            new[] { F.Pick("ProfileSteel", "Çeliku i profilit", ("S235", "S235"), ("S275", "S275"), ("S355", "S355"), ("S460", "S460")), F.N("GammaM0", "γM0", "", 1, 1.1) }, checks: new[] { "Mbulimi i betonit mbi profilin", "ρs", "δ", "NEd ≤ Npl", "MEd ≤ αM", "Përkulja në dy drejtime" });
        yield return K("RK-26", "Konsola e shkurtër në kolonë", "ac ≤ z0: shtylla e betonit dhe lidhja sipër Ftd = FEd·ac/z0 + HEd·(1 + aH/z0), me laqe që fillojnë jashtë pllakës; stafa horizontale ≥ 25% e lidhjes kur ac ≤ 0.5·hc.", "EC2 6.5, J.3", _ => "ac ≤ z0, tanθ 1 – 2.5",
            RuleHow.Checked, models: new[] { "KS-14" }, checks: new[] { "Konsola " });
        yield return K("RK-27", "Hekuri nga analiza", "Me forcat e MIDAS-it programi e llogarit kolonën vetë: përkulje biaksiale me shufrat e vendosura për çdo kombinim, me betonin sipas diagramës parabolë–drejtkëndësh (edhe te kolonat e rrumbullakëta, L, T dhe te muret). Kur seksioni nuk mjafton, propozon një më të madh.", "EC2 3.1.7(1), 5.8.9, 6.1", _ => "MEd/MRd ≤ 100%",
            RuleHow.Checked, checks: new[] { "Përkulja biaksiale", "Seksioni mjafton", "As nga MIDAS", "As ≥ As,nev" });
        yield return K("RK-28", "Kolonat e njëjta, një armim", "Pas analizës çdo kolonë ka forcat e veta. Kolonat me të njëjtat kate, seksione dhe nyje marrin një armim, për kërkesën më të madhe të secilit kat, sa kohë hekuri i grupit nuk rritet më shumë se kaq. Dalin me një markë dhe një fletë; kontrolli i secilës mbetet me forcat e veta. 0 = çdo kolonë më vete.", "", r => r.ColumnAlike <= 0 ? "çdo kolonë më vete" : $"≤ {Num.F(r.ColumnAlike)}% hekur më shumë",
            RuleHow.Applied, new[] { F.N("ColumnAlike", "Hekuri më shumë", "%", 0, 30) });
    }

    static IEnumerable<RuleItem> BeamRules()
    {
        RuleItem T(string id, string title, string text, string clause, Func<Urim, string>? shown, RuleHow how = RuleHow.Applied, F[]? fields = null,
                   Func<Urim, string?>? bad = null, string[]? models = null, string[]? checks = null, Func<VkProject, Urim, RuleResult>? model = null) => new()
        {
            Id = id, Group = Beams, Title = title, Text = text, Clause = clause, Shown = shown, How = how, Fields = fields ?? Array.Empty<F>(), Bad = bad,
            Models = models ?? Array.Empty<string>(), In = Cat.Beam, Checks = checks ?? Array.Empty<string>(), Model = model,
        };
        yield return T("RT-01", "Përmasat e traut", "Gjerësia ≤ min(bc + hw; 2bc) dhe aksi i traut ≤ bc/4 nga aksi i kolonës, që momentet të kalojnë në kolonë. Në DCH bw ≥ 20 cm.", "EC8 5.4.1.2.1, 5.5.1.2.1", _ => "bw ≤ min(bc + hw; 2bc)", RuleHow.Manual);
        yield return T("RT-02", "Hekuri më i vogël", "Sipër dhe poshtë në gjithë gjatësinë: ρ ≥ 0.5·fctm/fyk, dhe As ≥ max(0.26·fctm/fyk; 0.13%)·b·d.", "EC8 5.4.3.1.2(5)P, EC2 9.2.1.1(1)", r => "≥ " + Pc(0.5 * Eurocode.Fctm(r.Fck) / r.Fyk), RuleHow.Checked, checks: new[] { "As,min", "Hekuri gjatësor" });
        yield return T("RT-03", "Hekuri më i madh", "≤ 4% e prerjes jashtë mbivendosjeve; në zonën kritike ρmax = ρ′ + 0.0018·fcd/(μφ·εsy,d·fyd).", "EC2 9.2.1.1(3), EC8 5.4.3.1.2(4)b", _ => "≤ 4%", RuleHow.Checked, checks: new[] { "As,max", "ρ sipër ≤ ρmax" });
        yield return T("RT-04", "Hekuri i shtypur në mbështetje", "Në zonën kritike hekuri poshtë ≥ gjysma e atij sipër, përveç atij të llogaritjes.", "EC8 5.4.3.1.2(4)a", _ => "≥ 0.5·As,sipër", RuleHow.Checked, checks: new[] { "As,shtypur" });
        yield return T("RT-05", "Diametrat e traut", "Pak diametra: Ø kryesor provohet i pari; më i vogël vetëm kur kolona është e ngushtë për të (shih Ø që kalon nëpër nyje). DCH kërkon 2Ø14 sipër e poshtë në gjithë gjatësinë dhe ¼ e hekurit sipër të mbështetjeve të vazhdojë gjithë traun; në DCM 2Ø14 vetëm kur e zgjedh këtu.", "EC8 5.5.3.1.3(5)P", r => (r.BeamDiaMain > 0 ? $"Ø{r.BeamDiaMain} kryesor; " : "") + $"Ø{string.Join("/", r.BeamDia)}", RuleHow.Checked,
            new[] { F.N("BeamDiaMain", "Ø kryesor (0 = më i vogli që mjafton)", "mm", 0, 32), F.Dia("BeamDia", "Diametrat"), F.Flag("BeamMin2d14", "2Ø14 edhe në DCM") }, r => If(Dch(r) && r.BeamDia.Max() < 14, "DCH kërkon ≥ Ø14"), checks: new[] { "Të paktën 2Ø14" });
        yield return T("RT-06", "Zona e dendur", "lcr = hw në DCM, 1.5·hw në DCH, nga faqja e kolonës. Studio e zgjat deri te kjo pjesë e dritës. Trau që mban kolonë ose mur është i dendur edhe 2·hw nga secila anë e tij.", "EC8 5.4.3.1.2(1)P, (2), 5.5.3.1.3(1)P", r => $"max({(Dch(r) ? "1.5hw" : "hw")}; {Num.F(r.BeamDenseFraction)}·ln)", RuleHow.Applied,
            new[] { F.N("BeamDenseFraction", "Pjesa e dritës", "ln", 0, 0.5) }, models: new[] { "TR-01" });
        yield return T("RT-07", "Hapi i stafave në zonën e dendur", "DCM: min(hw/4; 24Øst; 22.5 cm; 8Ø). DCH: min(hw/4; 24Øst; 17.5 cm; 6Ø). Praktika e studios: 10 cm.", "EC8 5.4.3.1.2(6)P, 5.5.3.1.3(6)P", r => $"≤ {Cm(r.BeamStirrupCrit)}", RuleHow.Checked,
            new[] { F.Cm("BeamStirrupCrit", "Hapi i dendur", 5, 25) }, r => If(r.BeamStirrupCrit > (Dch(r) ? 175 : 225), "mbi kufirin e EC8"), new[] { "TR-01" }, new[] { "Hapi i stafave në zonën kritike" });
        yield return T("RT-08", "Hapi i stafave në mes", "≤ 0.75·d, dhe aq sa duhet për prerjen.", "EC2 9.2.2(6)", r => $"≤ min(0.75d; {Cm(r.BeamStirrupMid)})", RuleHow.Checked, new[] { F.Cm("BeamStirrupMid", "Hapi në mes", 5, 40) }, models: new[] { "TR-01" }, checks: new[] { "Hapi i stafave në mes" });
        yield return T("RT-09", "Stafa e parë e traut", "≤ 5 cm nga faqja e kolonës.", "EC8 5.4.3.1.2(6)P", _ => "5 cm", RuleHow.Checked, checks: new[] { "Stafa e parë nga faqja" });
        yield return T("RT-10", "Stafat më të pakta", "ρw = Asw/(s·bw) ≥ 0.08·√fck/fyk. Kur prerja kërkon më shumë: hapi zvogëlohet deri 7.5 cm, pastaj Ø më i madh deri te vlera këtu, pastaj më shumë degë.", "EC2 9.2.2(5), 6.2.3", r => "≥ " + Num.F(100 * Eurocode.RhoWMin(r.Fck, r.Fyk), "0.000") + $"%; deri Ø{r.BeamStirrupDiaMax}", RuleHow.Checked, new[] { F.N("BeamStirrupDiaMax", "Stafa deri Ø", "mm", 8, 16) }, models: new[] { "TR-01" }, checks: new[] { "ρw" });
        yield return T("RT-21", "Prerja nga forcat e analizës", "VEd më e madhja ndërmjet analizës dhe kapacitetit, γRd·ΣMRb/lcl + prerja e ngarkesave te kombinimi sizmik, me hekurin e vendosur. Pa forca nga analiza kontrollohet vetëm γRd·ΣMRb/lcl. Skajet dhe mesi llogariten veç. cotθ: 1 (45°) jep më shumë stafa; EC2 lejon deri 2.5, DCH kërkon 1 te zonat kritike.", "EC8 5.4.2.2, 5.5.2.1, 5.5.3.1.2(2), EC2 6.2.3", r => $"cotθ = {Num.F(r.BeamCot, "0.0")}, γRd = {Num.F(r.GammaRdBeam, "0.0")}", RuleHow.Checked,
            new[] { F.N("BeamCot", "cotθ", "", 1, 2.5) }, r => If(Dch(r) && r.BeamCot > 1, "DCH: cotθ = 1 te zonat kritike"), models: new[] { "TR-01" }, checks: new[] { "Prerja te skajet", "Prerja në mes", "Shtypja e betonit nga prerja", "Prerja nga kapaciteti γRd" });
        yield return T("RT-23", "Përdredhja", "Mbi TRd,c trau armohet për përdredhje bashkë me prerjen: çdo krah i stafës së jashtme merr edhe TEd/(2·Ak·fywd·cotθ), hekuri gjatësor Asl ndahet përgjysmë sipër e poshtë, në faqet anësore ka shufra çdo ≤ 35 cm, hapi ≤ uk/8. Betoni: TEd/TRd,max + VEd/VRd,max ≤ 1.", "EC2 6.3.2, 9.2.3", r => $"30×50: TRd,c = {Num.F(Analysis.ForceDesign.TRdc(300, 500, r), "0.0")} kNm", RuleHow.Checked, checks: new[] { "Përdredhja" });
        yield return T("RT-11", "Këmbët e stafës në gjerësi", "Largësia tërthore e këmbëve ≤ min(0.75·d; 60 cm). Studio shton stafë të dytë kur trau është më i gjerë se vlera këtu. Në çdo kënd stafe rri një shufër gjatësore: kryesoret aq sa duhen, këndet që mbeten i zë montimi i hollë, që numërohet te As.", "EC2 9.2.2(8), 8.5(1)", r => $"≤ {Cm(r.BeamLegSpacing)}" + (!r.BeamCornerBars ? "" : r.BeamFitDia > 0 ? $", montim Ø{r.BeamFitDia}" : ", kryesore në çdo kënd"), RuleHow.Checked,
            new[] { F.Cm("BeamLegSpacing", "Largësia e këmbëve", 15, 60), F.Cm("BeamLegMin", "Mesatarisht jo më afër se", 5, 20), F.Flag("BeamCornerBars", "Një shufër në çdo kënd të stafës"), F.N("BeamFitDia", "Ø i montimit (0 = kryesore në çdo kënd)", "mm", 0, 16) }, models: new[] { "TR-02" }, checks: new[] { "Largësia tërthore", "Stafë e mbyllur në çdo vend", "Një shufër në çdo kënd të stafës" });
        yield return T("RT-12", "Shtesat sipër mbi mbështetje", "Zgjaten nga aksi me këtë pjesë të hapësirës, dhe jo më pak se zarfi i momentit + lbd. Kontrollohet në çdo vend të traut: As e vendosur, me ankorimin e skajeve, ≥ As e zarfit të zhvendosur me al.", "EC2 9.2.1.3", r => $"{Num.F(r.BeamExtraFactor)}·l", RuleHow.Checked, new[] { F.N("BeamExtraFactor", "Pjesa e hapësirës", "l", 0.15, 0.5) }, checks: new[] { "Shufrat mbulojnë momentin" });
        yield return T("RT-13", "Copat e hekurit vazhdues", "Një copë mbulon kaq hapësira; mbivendosjet sipër në mes të hapësirës, poshtë pranë mbështetjes. Kur del > 12 m, një hapësirë.", "", r => $"çdo {r.BeamPieceSpans} akse", RuleHow.Applied, new[] { F.N("BeamPieceSpans", "Hapësira për copë", "akse", 1, 4) });
        yield return T("RT-14", "Stafat te mbivendosja e traut", "Hapi ≤ min(h/4; 10 cm) në gjithë gjatësinë e mbivendosjes.", "EC8 5.6.3(3)P, (4)", r => r.BeamLapStirrups ? "≤ min(h/4; 10 cm)" : "nuk zbatohet", RuleHow.Applied, new[] { F.Flag("BeamLapStirrups", "Zbatohet") },
            r => If(!r.BeamLapStirrups, "EC8 e kërkon te trarët parësorë"), new[] { "TR-06" });
        yield return T("RT-15", "Ø që kalon nëpër nyje", "Shufra e traut nëpër kolonë: Ø/hc ≤ 7.5·fctm/(γRd·fyd)·(1 + 0.8·νd)/(1 + 0.75·kD·ρ′/ρmax).", "EC8 5.6.2.2(2)", r => $"hc = 40 cm: ≤ Ø{Num.F(Math.Floor(Eurocode.JointBarMax(400, r.Fck, r.Fyk, Dch(r), true, 0.5)))}", RuleHow.Checked, checks: new[] { "Ø nëpër nyjen" });
        yield return T("RT-16", "Ankorimi në kolonën e skajit", "Shufrat sipër kthehen poshtë dhe ato poshtë kthehen lart, të gjitha brenda stafave të kolonës, përtej mesit të saj. Sipër gjatësia matet nga faqja e kolonës: pjesa horizontale × 0.7 (lidhje e dobët kur h > 25 cm) + këmba, kundrejt α1·(Ø/4)·σsd/fbd; këmba zbret me 5 cm derisa mjafton. Te trau më i gjerë se mbështetja numërohen vetëm shufrat që hyjnë në betonin e kolonës ose të murit: shtesat mblidhen mbi kolonë, brenda stafave të saj. Poshtë shufrat mbajnë te faqja forcën e prerjes VEd·cotθ/2 jo më pak se ¼ e hekurit të mesit; te nyja me kolonën edhe gjysmën e hekurit sipër. Në DCH ankorimi matet nga 5Ø brenda faqes së nyjes.", "EC8 5.6.2.2(1)P, 5.6.1(3)P, EC2 8.4.2, 8.4.4, 9.2.1.4", r => $"këmba ≥ 15 cm; Ø16: lb,rqd {Num.Cm(Num.Up(Eurocode.LbRqd(16, r.Fck, r.Fyk), 10))} cm", RuleHow.Checked, models: new[] { "HE-01" }, checks: new[] { "Ankorimi te skaji", "Ankorimi poshtë te skaji" });
        yield return T("RT-17", "Hekuri anësor", "Shufra në faqet anësore kur trau është i lartë. EC2 e kërkon nga h = 100 cm; studio e vë më herët.", "EC2 7.3.3(3)", r => $"h ≥ {Cm(r.BeamSkinMinH)}: Ø{r.BeamSkinDia} çdo {Cm(r.BeamSkinSpacing)}", RuleHow.Applied,
            new[] { F.Cm("BeamSkinMinH", "Kur h ≥", 40, 120), F.Dia("BeamSkinDia", "Ø"), F.Cm("BeamSkinSpacing", "Hapi", 10, 40) }, r => If(r.BeamSkinMinH > 1000, "EC2: nga h = 100 cm"));
        yield return T("RT-18", "Stafa varëse te trau sekondar", "Reaksioni i traut sekondar varet lart me stafa shtesë brenda takimit.", "EC2 9.2.5", r => $"{r.BeamHangersPerSide} në çdo anë", RuleHow.Applied, new[] { F.N("BeamHangersPerSide", "Stafa në çdo anë", "copë", 1, 8) }, models: new[] { "TR-05" });
        yield return T("RT-19", "Kolonë ose mur mbi tra", "Trau që mban kolonë mbart gjithë NEd: stafa të dendura nën të dhe 2h nga çdo anë, pa mbivendosje të shufrave kryesore atje, trau jo më i ngushtë se kolona, akset një mbi një dhe ≥ 2 mbështetje mbi kolona ose mure. Muri sizmik nuk mbështetet mbi tra ose soletë. Është parregullsi në lartësi: shmange ku mundesh.", "EC8 5.4.1.2.5, 5.4.3.1.2(2), 4.2.3.3", _ => "stafa të dendura + 2h",
            RuleHow.Checked, checks: new[] { "Stafa të dendura nën", "Pa mbivendosje", "Gjerësia e traut nën", "Kolona mbi tra", "Muri mbi tra", "Asw/s nga NEd", "Aksi i kolonës", "Mbështetje të drejtpërdrejta" });
        yield return T("RT-20", "Hekuri nga analiza", "Hekuri i vendosur ≥ ai që kërkon MIDAS te skaji I, në mes dhe te skaji J, sipër, poshtë dhe për stafat.", "EC2 6.1, 6.2.3", _ => "As ≥ As,MIDAS", RuleHow.Checked, checks: new[] { "As sipër në", "As poshtë në", "Asw/s (MIDAS)" });
        yield return T("RT-22", "Trau pa forca nga MIDAS", "Derisa të vijnë forcat, trau llogaritet nga ngarkesat vertikale: trarët e katit si grilë mbi kolonat dhe muret, ngarkesa e soletës te trau më i afërt, 1.35·G + 1.5·Q me Q në të gjitha fushat dhe në fushat një po, një jo; kolona mbi tra me N nga katet sipër. Tërmeti nuk hyn te momentet: prandaj është vlerësim dhe forcat e MIDAS-it e zëvendësojnë. Kur shufrat e skajit nuk e ankorojnë dot momentin e vlerësuar, ai ulet te aq sa mbahet dhe pjesa tjetër shkon te mesi i hapësirës (δ ≥ 0.7 te kolona; te muri tërthor, që nuk është nyje plastike, deri 0.3); kontrolli e shkruan sa u ul. Trarët e njëjtë në disa kate e ndajnë të njëjtën ulje dhe mbeten një tip.", "EC2 5.1.3, 5.3, 5.5(4), EN 1990 6.4.3.2", r => r.BeamFromLoads ? "vlerësim nga ngarkesat" : "vetëm hekuri më i pakët", RuleHow.Checked,
            new[] { F.Flag("BeamFromLoads", "Llogarit nga ngarkesat") }, r => If(!r.BeamFromLoads, "trarët pa forca marrin vetëm hekurin më të pakët"), checks: new[] { "Forcat e traut" });
        yield return T("RT-24", "Ulja e trarëve", "Nën G + ψ2·Q, nga kurbatura me hekurin e vendosur: plasaritja (ζ), zvarritja Ecm/(1 + φ), tkurrja dhe soleta e trupëzuar beff. Mbi kufirin kallëpi ngrihet në mes, të paktën 1 cm, me hap 5 mm dhe jo më shumë se vetë kufiri; ngritja shkruhet te shënimet e fletës K-B. Muret ndarëse ndërtohen kur trau mban vetëm peshën vetjake dhe një pjesë e zvarritjes ka ndodhur: ulja që vjen pas tyre krahasohet me L/500 dhe, kur e kalon, del si vërejtje (te kati pa kat sipër nuk matet).", "EC2 7.4.1(4), 7.4.1(5), 7.4.3", r => r.BeamSagLimit <= 0 ? "nuk kontrollohet" : $"≤ L/{Num.F(r.BeamSagLimit)}{(r.BeamCamber ? ", me ngritje të kallëpit" : "")}{(r.BeamSagWalls > 0 ? $"; pas mureve ≤ L/{Num.F(r.BeamSagWalls)}{(r.BeamSagStrict ? "" : " (vërejtje)")}" : "")}; φ = {Num.F(r.BeamCreep)}", RuleHow.Checked,
            new[] { F.N("BeamSagLimit", "Kufiri L /", "", 0, 1000), F.Flag("BeamCamber", "Ngri kallëpin kur duhet"), F.N("BeamSagWalls", "Pas mureve L /", "", 0, 1000), F.Flag("BeamSagStrict", "Mbi të trau nuk kalon"), F.N("BeamSagDone", "Zvarritja para mureve", "%", 0, 100), F.N("BeamCreep", "Zvarritja φ", "", 0, 5), F.N("BeamShrink", "Tkurrja", "‰", 0, 1) }, r => If(r.BeamSagLimit is > 0 and < 250, "EC2 7.4.1(4): jo më pak se L/250"), checks: new[] { "Ulja e traut", "Ulja pas ndërtimit" });
        yield return T("RT-26", "Plasaritja e trarëve", "Me ngarkesat pothuajse të përhershme (G + ψ2·Q) plasaritja nuk kalon wk, sipër dhe poshtë, te çdo vend i traut. Programi llogarit hekurin e nevojshëm me Ø më të madh të trarëve dhe kontrollon atë që është vendosur; ku as 0.7·Mcr nuk arrihet, betoni quhet i paplasaritur.", "EC2 7.3.1, 7.3.4", r => r.BeamCrack <= 0 ? "nuk kontrollohet" : $"wk ≤ {Num.F(r.BeamCrack)} mm", RuleHow.Checked,
            new[] { F.N("BeamCrack", "wk", "mm", 0, 0.4) }, r => If(r.BeamCrack <= 0, "plasaritja nuk kontrollohet") ?? If(r.BeamCrack > 0.3, "tabela 7.1N: 0.3 mm për XC2–XC4, 0.4 mm vetëm për ambient të thatë"), checks: new[] { "Plasaritja e traut" });
        yield return T("RT-25", "Trarët e njëjtë, një armim", "Pas analizës çdo kat ka forcat e veta. Trarët me të njëjtën gjeometri marrin një armim, për mbështjellësen e forcave të tyre, sa kohë hekuri i grupit nuk rritet më shumë se kaq dhe shufrat nuk hollohen. Dalin me një markë dhe një fletë; kontrolli i secilit mbetet me forcat e veta. Trau me armim me dorë, ai që nuk kalon dhe ai që mban kolonë rrinë më vete. 0 = çdo tra më vete.", "", r => r.BeamAlike <= 0 ? "çdo tra më vete" : $"≤ {Num.F(r.BeamAlike)}% hekur më shumë",
            RuleHow.Applied, new[] { F.N("BeamAlike", "Hekuri më shumë", "%", 0, 30) });
    }

    static IEnumerable<RuleItem> WallRules()
    {
        RuleItem M(string id, string title, string text, string clause, Func<Urim, string>? shown, RuleHow how = RuleHow.Applied, F[]? fields = null,
                   Func<Urim, string?>? bad = null, string[]? models = null, string[]? checks = null, Func<VkProject, Urim, RuleResult>? model = null) => new()
        {
            Id = id, Group = Walls, Title = title, Text = text, Clause = clause, Shown = shown, How = how, Fields = fields ?? Array.Empty<F>(), Bad = bad,
            Models = models ?? Array.Empty<string>(), In = Cat.Wall, Checks = checks ?? Array.Empty<string>(), Model = model,
        };
        yield return M("RM-01", "Trashësia e murit", "Muri sizmik ≥ max(15 cm; lartësia e lirë e katit / 20).", "EC8 5.4.1.2.3(1)", _ => "≥ max(15 cm; hs/20)", RuleHow.Checked, checks: new[] { "Trashësia e murit" },
            model: (p, _) => Look(p.Of(Cat.Wall).Where(e => e.B > 0), e =>
            {
                double hs = e.H > 0 ? e.H : Math.Abs(e.P2.Z - e.P1.Z), t = WallDesign.MinThickness(hs > 500 ? hs : 3000);
                return e.B < t - 1 ? $"t = {Num.Cm(e.B)} < {Num.Cm(t)} cm" : null;
            }));
        yield return M("RM-02", "Vertikalet e trupit", "0.2% – 4% e prerjes, gjysma në çdo faqe.", "EC2 9.6.2(1), (2)", _ => "0.2% – 4%", RuleHow.Checked, models: new[] { "MU-04" }, checks: new[] { "ρv", "Rrjetë në të dy faqet", "Rrjeta vertikale" });
        yield return M("RM-03", "Hapi i trupit", "Vertikalet ≤ min(3t; 40 cm), horizontalet ≤ 40 cm; në DCH të dyja ≤ min(25 cm; 25Ø).", "EC2 9.6.2(3), 9.6.3(2), EC8 5.5.3.4.5(15)", r => Cm(r.WallBodySpacing), RuleHow.Checked, new[] { F.Cm("WallBodySpacing", "Hapi i rrjetave", 7.5, 40) },
            r => If(r.WallBodySpacing > (Dch(r) ? 250 : 400), $"≤ {(Dch(r) ? 25 : 40)} cm"), checks: new[] { "Hapi vertikal", "Hapi horizontal" });
        yield return M("RM-04", "Horizontalet e trupit", "≥ max(25% e vertikaleve; 0.1% e prerjes; në DCH 0.2%) dhe sa kërkon prerja.", "EC2 9.6.3(1), EC8 5.5.3.4.5(13)", _ => "≥ max(0.25·Asv; 0.1%)", RuleHow.Checked, checks: new[] { "Asw horizontal" });
        yield return M("RM-05", "Diametrat e trupit", "Ø i rrjetave; mur i hollë është ai me t ≤ 20 cm. DCH: Ø nga 8 mm deri t/8.", "EC8 5.5.3.4.5(15)", r => $"Ø{r.WallBodyDia} (t ≤ 20: Ø{r.WallThinDia})", RuleHow.Applied, new[] { F.Dia("WallBodyDia", "Trupi"), F.Dia("WallThinDia", "Mur i hollë") }, r => If(Dch(r) && Math.Min(r.WallBodyDia, r.WallThinDia) < 8, "DCH kërkon ≥ Ø8"));
        yield return M("RM-06", "Zona kritike e murit hcr", "Nga themeli: max(lw; hw/6), por ≤ 2·lw dhe ≤ hs (deri 6 kate) ose ≤ 2·hs (7 kate e lart).", "EC8 5.4.3.4.2(1)", _ => "max(lw; hw/6)");
        yield return M("RM-07", "Gjatësia e elementit skajor", "Skajet, qoshet dhe bashkimet armohen si kolonë me stafa: lc ≥ max(0.15·lw; 1.5·bw); kur νd > 0.15, në zonën kritike edhe sa zona e shtypur që shkërmoqet, xu·(1 − εcu2/εcu2,c). Ku muri takon kolonë, skajin e mban kolona: pa koloncinë, horizontalet hyjnë deri te faqja e përtejme.", "EC8 5.4.3.4.2(6), praktika e VAEKU-t", r => "≥ max(0.15lw; 1.5bw)" + (r.WallJointColumns ? "; koloncinë te T dhe +" : "") + (r.WallColumnEnds ? "; pa te kolona" : ""), RuleHow.Checked,
            fields: new[] { F.Flag("WallJointColumns", "Koloncina te bashkimet T dhe +"), F.Flag("WallColumnEnds", "Pa koloncinë ku muri takon kolonë"), F.Cm("WallJointArm", "Krahu i koloncinës ≥", 5, 60) },
            bad: r => If(!r.WallJointColumns, "bashkimet T dhe + pa koloncinë"), models: new[] { "MU-01", "MU-02", "MU-03" }, checks: new[] { "Gjatësia e skajit lc", "Kolona si skaj i murit" });
        yield return M("RM-08", "Trashësia e elementit skajor", "Ku skaji ngujohet (νd > 0.15) dhe nuk ka krah: ≥ 20 cm; ≥ hs/15 kur lc ≤ max(2bw; 0.2lw), përndryshe ≥ hs/10.", "EC8 5.4.3.4.2(7), (10)", _ => "≥ 20 cm, hs/15", RuleHow.Checked, models: new[] { "MU-01" }, checks: new[] { "Trashësia e elementit skajor" });
        yield return M("RM-09", "Vertikalet e skajit", "ρ ≥ 0.5% e elementit skajor, me Ø më të madh se trupi.", "EC8 5.4.3.4.2(8)", r => $"≥ {Pc(r.RhoWallBoundary)}, Ø{string.Join("/", r.WallEndDia)}", RuleHow.Applied,
            new[] { F.Pct("RhoWallBoundary", "ρ e skajit", 0.2, 4), F.Dia("WallEndDia", "Diametrat"), F.Cm("WallEndBarSpacing", "Hapi më i madh", 7.5, 25) },
            r => If(r.RhoWallBoundary < 0.005, "ρ < 0.5%") ?? If(r.WallEndBarSpacing > Eurocode.MaxRestrainedDistance(r.Class), $"≤ {Cm(Eurocode.MaxRestrainedDistance(r.Class))}"), new[] { "MU-01" });
        yield return M("RM-10", "Stafat e skajit", "Brenda hcr si kolona: min(b0/2; 17.5 cm; 8Ø). Çdo e dyta shufër mbahet nga stafa; kur νd > 0.15, shufrat e mbajtura janë ≤ 20 cm larg (DCH 15): rreshti i tepërt merr një C. Jashtë hcr sipas EC2, të dendura pranë soletave. Kur νd > 0.15, hapi (deri 7.5 cm) dhe pastaj Ø (8, 10, 12) zgjidhen që α·ωwd ≥ 30·μφ·(νd + ωv)·εsy,d·bc/b0 − 0.035.", "EC8 5.4.3.4.2(4), (9), (12), EC2 9.5.3", r => $"jashtë hcr ≤ {Cm(r.WallHoopNormal)}", RuleHow.Checked,
            new[] { F.Cm("WallHoopNormal", "Hapi jashtë hcr", 5, 40), F.Flag("WallHoopEnds", "Të dendura pranë soletave"), F.Cm("WallHoopEndMin", "Gjatësia e dendur ≥", 20, 150) }, models: new[] { "MU-01", "MU-02" },
            checks: new[] { "Ngujimi i skajeve", "ωwd i skajeve", "Shufrat e skajit të mbajtura" });
        yield return M("RM-11", "Lidhëset e trupit", "Stafa të vogla që lidhin dy rrjetat: ≥ 4 copë/m² kur vertikalet janë jashtë horizontaleve.", "EC2 9.6.4(2)", r => $"Ø{r.WallLinkDia}, çdo {Cm(r.WallLinkGrid)}", RuleHow.Applied,
            new[] { F.Dia("WallLinkDia", "Ø"), F.Cm("WallLinkGrid", "Rrjeta", 20, 60) }, r => If(1e6 / (r.WallLinkGrid * r.WallLinkGrid) < 4 - 1e-6, "nën 4 copë/m²"), new[] { "MU-04" });
        yield return M("RM-12", "Vertikalet kat për kat", "Çdo shufër del l0 mbi soletë. \"Po\" = grupet e zhvendosura të Objektit D, me copa që ndajnë 12 m pa firo.", "", r => r.WallVertStagger ? "grupe të zhvendosura" : "l0 mbi çdo soletë", RuleHow.Applied,
            new[] { F.Flag("WallVertStagger", "Grupe të zhvendosura"), F.Metre("WallVertPiece", "Copa e mesme e grupeve", 2, 12) });
        yield return M("RM-13", "Horizontalet te skajet", "Të drejta deri te faqja e skajit, të thyera brenda stafave (Objekti D). Opsion: stafa të mbyllura për gjithë krahun.", "", r => r.WallHorHoops ? "stafa të mbyllura" : r.WallHorCrank ? "të drejta, të thyera brenda skajit" : "me L / U", RuleHow.Applied,
            new[] { F.Flag("WallHorCrank", "Të thyera brenda skajit"), F.Flag("WallHorHoops", "Stafa të mbyllura") }, models: new[] { "MU-02" });
        yield return M("RM-14", "Maja e murit dhe skajet e lira", "Vertikalet kthehen 90° në soletë (krahu 10Ø, ≥ 15 cm) ose mbyllen me kapëse U. Krahu 0 = l0.", "EC2 8.4.4", r => r.WallTopHook ? "kthim 90°" : $"U Ø{r.WallCapDia}", RuleHow.Applied,
            new[] { F.Flag("WallTopHook", "Kthim 90°"), F.Dia("WallCapDia", "Ø i kapëses U"), F.Cm("WallCapLeg", "Krahu i U-së (0 = l0)", 0, 150), F.Cm("WallCrankMax", "Kthesë kur faqja hyn deri", 0, 15) }, models: new[] { "MU-07" });
        yield return M("RM-15", "Rreth dyerve dhe dritareve", "Dy shufra në çdo anë që zëvendësojnë hekurin e prerë, dhe diagonale në qoshe.", "", r => $"Ø{r.OpeningBarDia}, diagonale Ø{r.OpeningDiagDia}", RuleHow.Applied, new[] { F.Dia("OpeningBarDia", "Anash"), F.Dia("OpeningDiagDia", "Diagonalet") });
        yield return M("RM-16", "Arkitra", "Shufra lart dhe poshtë me kthim 90°, në çdo anë ≥ As,min (EC2 9.2.1.1), stafa të dendura në gjithë gjatësinë, hekur anësor kur h > 50 cm. Me forcat e MIDAS-it arkitra llogaritet si tra që lidh copat e murit: momenti dhe tërheqja te dy faqet e hapjes, dhe prerja. Te muret sizmike stafat mbajnë edhe prerjen që i përgjigjet momentit të hekurit të vendosur, me hap ≤ min(h/4; 24Ø e stafës; 22.5 cm; 8Ø). Pa analizë merret ngarkesa e soletës. Kur Ø e zgjedhur nuk mjafton, programi kalon te Ø20, edhe në dy rreshta, pastaj te stafa Ø10 dhe Ø12; kur as kjo nuk mjafton, deri 20% e prerjes së tërmetit u kalon arkitrave të kateve të tjera mbi të njëjtën hapje. Mbi dritare vihet arkitër vetëm kur hekuri rreth saj nuk mjafton. Trau lidhës i shkurtër (l/h ≤ 3) me VEd > fctd·bw·d kërkon diagonale (DCH).", "EC2 6.1, 6.2.3, EC8 5.4.2.2, 5.4.2.4(3), 5.4.3.1.2(6), 5.5.3.5", r => $"{r.LintelBars}Ø{r.LintelDia}, stafa çdo {Cm(r.LintelStirrupSpacing)}", RuleHow.Checked,
            new[] { F.Dia("LintelDia", "Shufrat"), F.N("LintelBars", "Copë për shtresë", "copë", 2, 6), F.Pct("LintelShare", "Rishpërndarja mes kateve", 0, 20), F.Cm("LintelStirrupSpacing", "Hapi i stafave", 5, 20), F.Flag("LintelHooks", "Kthim 90°"), F.Dia("LintelSkinDia", "Hekuri anësor"), F.Cm("LintelSkinSpacing", "Hapi anësor", 10, 40) }, models: new[] { "MU-05", "MU-06" }, checks: new[] { "Arkitra: përkulja", "Arkitra: stafat", "Arkitra: betoni", "Arkitra: ankorimi", "Arkitra: diagonalet" });
        yield return M("RM-17", "Muri i bazamentit: dheu dhe uji", "Shtytja në qetësi K0 = 1 − sin φ′, mbingarkesa dhe uji (thellësia nën tokë; −1 = pa ujë). Merri nga raporti gjeoteknik.", "EC7 9.5", r => $"K0 = {Num.F(r.SoilK0)}, γ = {Num.F(r.SoilGamma)} kN/m³", RuleHow.Checked,
            new[] { F.N("SoilK0", "K0", "", 0.2, 1), F.N("SoilGamma", "γ e dheut", "kN/m³", 14, 24), F.N("Surcharge", "Mbingarkesa", "kPa", 0, 60), F.N("WaterDepth", "Uji nën tokë", "m", -1, 20), F.Flag("SoilSeismic", "Shtytja sizmike (EC8-5 E.9)") }, checks: new[] { "Shtytja e dheut" });
        yield return M("RM-18", "Muri i bazamentit: hekuri dhe mbulesa", "Mbulesa e faqes nga dheu, diametrat e vertikaleve, këmba e themelit dhe kunja me shiritin e ujit.", "EC2 4.4.1", r => $"c = {Cm(r.CoverEarth)}, Ø{string.Join("/", r.BasementDia)}", RuleHow.Applied,
            new[] { F.Cm("CoverEarth", "Mbulesa nga dheu", 2.5, 8), F.Dia("BasementDia", "Vertikalet"), F.Cm("Kicker", "Kunja", 5, 30), F.Cm("FootToe", "Dalja e themelit", 0, 200), F.Cm("TerrainDrop", "Terreni nën majë", 0, 200) }, r => If(r.CoverEarth < 40, "nga dheu ≥ 4 cm (XC2 + 10 mm)"));
        yield return M("RM-19", "Çarjet dhe fugat", "wk ≤ 0.3 mm, 0.2 mm kur duhet i papërshkueshëm. Fugat e tkurrjes ulin hekurin horizontal që kërkojnë çarjet e hershme.", "EC2 7.3, EN 1992-3", r => $"wk = {Num.F(r.CrackWidth)} mm, fuga çdo {Num.F(r.WallJointSpacing / 1000)} m", RuleHow.Applied,
            new[] { F.N("CrackWidth", "wk", "mm", 0.05, 0.4), F.N("EarlyAgeFct", "fct,eff / fctm", "", 0.3, 1), F.Metre("WallJointSpacing", "Fuga çdo", 3, 30) }, r => If(r.CrackWidth > 0.3, "mbi 0.3 mm"));
        yield return M("RM-20", "Forca aksiale e murit", "νd = NEd/(Ac·fcd) ≤ 0.40 (DCH 0.35). NEd e situatës sizmike (G + ψ2·Q) vlerësohet nga sipërfaqja e ndikimit, kat për kat; te kafazi ndahet në gjithë prerjen. Kur forcat e mureve janë marrë nga MIDAS, NEd është ajo e kombinimit sizmik, bashkë me tërmetin. Vlera me dorë te paneli i murit (NEd) ka përparësi.", "EC8 5.4.3.4.1(2), 5.5.3.4.1(2)", r => Dch(r) ? "≤ 0.35" : "≤ 0.40", RuleHow.Checked, checks: new[] { "νd i murit" });
        yield return M("RM-21", "Ku muri ndryshon kënd", "Koloncinë me stafa në të dy krahët, në gjithë lartësinë (jo kur te kthesa është një kolonë). Mbi 100° stafa është një e vetme e mbyllur që thyhet bashkë me murin, me një vertikale në secilën faqe te kthesa të lidhura me stafë C; te këndet më të vogla stafat e dy krahëve kapërthehen.", "EC2 9.6.4, EC8 5.4.3.4.2, praktika e VAEKU-t", r => r.WallJointColumns ? "stafë e thyer mbi 100°" : "pa koloncinë",
            bad: r => If(!r.WallJointColumns, "kthesat e murit pa koloncinë"), models: new[] { "MU-02" });
        yield return M("RM-22", "Shtyllëzat pranë derës", "Pjesa e murit deri në 4 herë trashësinë llogaritet si kolonë: vertikale në të dy faqet dhe stafa të mbyllura me hap ≤ min(20Ø; t; 40 cm).", "EC2 9.6.1(1), 9.5.3(3)", _ => "≤ min(20Ø; t; 40 cm)", RuleHow.Checked, checks: new[] { "Shtyllëzat pranë derës" });
        yield return M("RM-23", "Muri nga forcat e analizës", "Çdo prerje (këmba dhe koka e çdo kati, çdo copë mes dyerve) kontrollohet me N, M dhe V nga MIDAS për të gjitha kombinimet dhe shenjat e tërmetit: përkulja në të dy drejtimet bashkë me rendin e dytë, dhe prerja. Te muret e lartë momenti merret nga mbështjellësja lineare e zhvendosur; prerja e tërmetit rritet 1.5 herë, në DCH nga momenti që mban baza. Hekuri që mungon shtohet te skajet, pastaj te trupi; kati poshtë nuk ka më pak se ai lart. cotθ i shtyllëzave të betonit te prerja:",
            "EC2 6.1, 6.2.3, 5.8.8; EC8 5.4.2.4(4)–(8), 5.5.2.4.1, 5.5.3.4", r => $"V × {(Dch(r) ? "ε ≤ q" : "1.5")}, cotθ = {Num.F(r.WallCot)}", RuleHow.Checked,
            new[] { F.N("WallCot", "cotθ", "", 1, 2.5) }, r => If(Dch(r) && r.WallCot > 1, "DCH: cotθ = 1 te zonat kritike"), checks: new[] { "N dhe M te muri", "Prerja e murit" });
    }

    static IEnumerable<RuleItem> SlabRules()
    {
        RuleItem S(string id, string title, string text, string clause, Func<Urim, string>? shown, RuleHow how = RuleHow.Applied, F[]? fields = null,
                   Func<Urim, string?>? bad = null, string[]? models = null, string[]? checks = null) => new()
        {
            Id = id, Group = Slabs, Title = title, Text = text, Clause = clause, Shown = shown, How = how, Fields = fields ?? Array.Empty<F>(), Bad = bad,
            Models = models ?? Array.Empty<string>(), In = Cat.Slab, Checks = checks ?? Array.Empty<string>(),
        };
        yield return S("RS-01", "Hekuri më i vogël i soletës", "As,min = max(0.26·fctm/fyk; 0.13%)·b·d në drejtimin kryesor.", "EC2 9.3.1.1(1), 9.2.1.1(1)", r => $"h = 20: {Num.F(Math.Ceiling(Eurocode.AsMinFlexure(1000, 170, r.Fck, r.Fyk)))} mm²/m", RuleHow.Checked, models: new[] { "SO-01" }, checks: new[] { "As ", "Rrjeta e poshtme" });
        yield return S("RS-02", "Hapi i shufrave", "Kryesoret ≤ min(3h; 40 cm), dytësoret ≤ min(3.5h; 45 cm); te momenti më i madh ≤ min(2h; 25 cm) dhe min(3h; 40 cm).", "EC2 9.3.1.1(3)", _ => "≤ min(3h; 40 cm)", RuleHow.Checked, checks: new[] { "Hapi " });
        yield return S("RS-03", "Hekuri dytësor", "≥ 20% e hekurit kryesor te soletat në një drejtim.", "EC2 9.3.1.1(2)", _ => "≥ 20%");
        yield return S("RS-04", "Rrjeta më e hollë", "Rrjeta që vihet kudo, edhe kur llogaritja kërkon më pak.", "", r => $"Ø{Num.F(r.SlabMinDia)}/{Num.F(r.SlabMinSpacing / 10)}", RuleHow.Applied, new[] { F.Dia("SlabMinDia", "Ø"), F.Cm("SlabMinSpacing", "Hapi", 10, 30) });
        yield return S("RS-05", "Diametrat dhe hapat", "Programi zgjedh prej tyre rrjetën më të lehtë që mjafton.", "", null, RuleHow.Applied, new[] { F.Dia("SlabDia", "Diametrat"), F.Steps("SlabSpacing", "Hapat") }, models: new[] { "SO-01" });
        yield return S("RS-06", "Shtesat sipër mbi trarë", "Zgjaten kaq pjesë e dritës nga faqja, me këmbë poshtë.", "EC2 9.2.1.3", r => $"{Num.F(r.SlabExtraReach)}·ln", RuleHow.Checked, new[] { F.N("SlabExtraReach", "Pjesa e dritës", "ln", 0.15, 0.5) }, models: new[] { "SO-02" }, checks: new[] { "Zgjatja e shtesave" });
        yield return S("RS-07", "Skaji i lirë", "Mbyllet me U me krahë ≥ 2h dhe shufra gjatësore në qoshe.", "EC2 9.3.1.4", _ => "U, krahu ≥ 2h", models: new[] { "SO-03" });
        yield return S("RS-08", "Rreth hapjeve", "Shufra në çdo anë, që zëvendësojnë të prerat, me ankorim përtej qoshes.", "EC2 9.3.1.4", r => $"{r.SlabTrimCount}Ø{Num.F(r.SlabTrimDia)}", RuleHow.Applied, new[] { F.N("SlabTrimCount", "Copë në anë", "copë", 1, 6), F.Dia("SlabTrimDia", "Ø"), F.Cm("SlabHoleNarrow", "Hapja që nuk e ndërpret hapësirën", 0, 200) });
        yield return S("RS-09", "Ngarkesat e soletave", "Përdoren kur programi armon vetë nga gjeometria. Me rezultate nga MIDAS përdoren ato.", "EC1 6.3.1", r => $"G2 {Num.F(r.SlabG2)}, Q {Num.F(r.SlabQ)} kN/m²", RuleHow.Applied,
            new[] { F.N("SlabG2", "Shtresat + muret", "kN/m²", 0, 15), F.N("SlabPartition", "prej tyre ndarëse", "kN/m²", 0, 5), F.N("SlabQ", "Banim / zyra", "kN/m²", 0.5, 10), F.N("SlabQOther", "Ballkone, tarraca", "kN/m²", 0.5, 10), F.N("SlabQPool", "Fundi i pishinës", "kN/m²", 0, 60), F.N("SlabEdgeG", "Parapeti në skajin e konsolit", "kN/m", 0, 20) });
        yield return S("RS-17", "Muret ndarëse të vizatuara", "Muri i vizatuar te plani i ngarkesave jep kN/m nga trashësia dhe lartësia e tij. Kur bie mbi soletë, ndarëset hiqen nga G2 e asaj fushe dhe muri merret si ngarkesë e shpërndarë e barazvlershme: një ngarkesë e përqendruar në mes jep P·l/4, dyfishin e së njëjtës ngarkese të shpërndarë (P·l/8).", "EC1 5.2.2, 6.3.1.2(8)",
            r => $"12 cm: {Num.F(r.MasonryG * 0.12 + r.PlasterG, "0.00")} kN/m² faqe, ×{Num.F(r.SlabLineFactor)} mbi soletë", RuleHow.Applied,
            new[] { F.N("MasonryG", "Tullë me vrima", "kN/m³", 4, 20), F.N("AeratedG", "Bllok i lehtë", "kN/m³", 3, 15), F.N("PlasterG", "Suva në dy anët", "kN/m²", 0, 2), F.N("DrywallG", "Kartongips", "kN/m²", 0.2, 2), F.N("FacadeG", "Fasadë xhami", "kN/m²", 0.2, 3), F.N("SlabLineFactor", "Mbi soletë ×", "", 1, 3) },
            r => If(r.SlabLineFactor < 1, "faktori ≥ 1"));
        yield return S("RS-10", "Trashësia nga ulja", "l/d ≤ kufiri i EC2 sipas sistemit (K = 1.0, 1.3, 1.5; konsol 0.4; pa trarë 1.2). Kur nuk kalon, rritet hekuri i hapësirës deri këtu; pas kësaj duhet trashësi.", "EC2 7.4.2", r => $"l/d ≤ K·(…), As deri {Num.F(r.SlabDeflMore, "0.0#")}×", RuleHow.Checked,
            new[] { F.N("SlabDeflMore", "As,vendosur / As,nevojshëm", "×", 1, 1.5) }, r => If(r.SlabDeflMore > 1.5, "EC2 7.4.2: jo mbi 1.5 herë"), checks: new[] { "Ulja" });
        yield return S("RS-11", "Pa trarë: shiritat e momentit", "Shiriti i kolonave merr 60–80% të momentit negativ dhe 50–70% të atij pozitiv.", "EC2 Aneksi I, tab. I.1", r => $"{Pc(r.FlatColNeg)} / {Pc(r.FlatColPos)}", RuleHow.Applied,
            new[] { F.Pct("FlatColNeg", "Negativi", 50, 100), F.Pct("FlatColPos", "Pozitivi", 40, 100) }, r => If(r.FlatColNeg is < 0.6 or > 0.8, "negativi 60–80%") ?? If(r.FlatColPos is < 0.5 or > 0.7, "pozitivi 50–70%"));
        yield return S("RS-12", "Pa trarë: hekuri mbi kolonë", "Gjysma e hekurit sipër brenda 0.125·l në çdo anë të kolonës; ≥ 2 shufra poshtë nëpër kolonë në çdo drejtim.", "EC2 9.4.1(2), (3)", r => $"shtesat {Num.F(r.FlatReach)}·l", RuleHow.Applied, new[] { F.N("FlatReach", "Gjatësia e shtesave", "l", 0.2, 0.5) });
        yield return S("RS-13", "Shpimi", "vEd ≤ vRd,c në perimetrin 2d; përndryshe dendësohen shtesat deri te ρl këtu, pastaj kunja deri te k·vRd,c. s0 ≤ 0.5d, sr ≤ 0.75d, st ≤ 1.5d. β e kolonës del nga momenti i saj kur ka analizë (6.39), jo nën 1.15 / 1.4 / 1.5. Te tërmeti soleta ndjek zhvendosjet e plota të objektit, prandaj momenti merret × q, por jo më shumë se ai që mban vetë soleta.", "EC2 6.4, 9.4.3; EC8 5.7", r => $"ρl ≤ {Pc(r.PunchRhoMax)}, kunja Ø{string.Join("/", r.StudDia)}", RuleHow.Checked,
            new[] { F.Pct("PunchRhoMax", "ρl para kunjave", 0.2, 2), F.N("PunchKMax", "Me kunja: vEd ≤ k·vRd,c", "", 1, 2), F.Dia("StudDia", "Kunjat"), F.Pick("PunchMoment", "Pa trarë: momenti i kolonës", ("tërmeti × q, deri te momenti që mban soleta", "2"), ("si del nga analiza", "1"), ("pa moment: β = 1.15 / 1.4 / 1.5", "0")) }, r => If(r.PunchMoment == 0, "β e thjeshtë vlen vetëm kur muret mbajnë gjithë tërmetin dhe dritat ndryshojnë deri 25% (EC2 6.4.3(6))") ?? If(r.PunchRhoMax > 0.02, "EC2 merr ρl ≤ 2%") ?? If(r.PunchKMax > 1.5, "EC2 6.4.5(1): kmax = 1.5"), new[] { "SO-05" }, new[] { "Shpimi " });
        yield return S("RS-14", "Pa trarë: sistemi sizmik", "EC8 nuk i mbulon plotësisht soletat pa trarë si sistem që mban tërmetin. Atë e mbajnë muret ose kornizat; soleta ndjek zhvendosjet.", "EC8 5.1.1(2)P", _ => "element dytësor", RuleHow.Manual);
        yield return S("RS-15", "Soleta transferuese", "Breza poshtë nën kolonat e transferuara; momenti P·a·b/l ulet me këtë faktor për vazhdimësinë.", "", r => $"Ø{string.Join("/", r.TransferDia)}, {Num.F(r.TransferBandFactor)}", RuleHow.Applied, new[] { F.Dia("TransferDia", "Diametrat"), F.N("TransferBandFactor", "Faktori", "", 0.6, 1) });
        yield return S("RS-18", "Momentet nga MIDAS", "Kur analiza është marrë, momentet Mxx, Myy dhe Mxy të çdo pllake bëhen moment projektimi sipas Wood-Armer për çdo kombinim. Majat mesatarizohen në një gjerësi (pa trarë dhe te radieri: shiriti i kolonave) dhe te mbështetja vlera çohet deri te faqja. Te radieri pjesa e tërmetit shumëzohet me γRd.", "EC2 F.1, 5.3.2.2(3); EC8 4.4.2.6(8)",
            r => r.SlabMidas switch { 1 => "vetëm MIDAS", 2 => "vetëm programi", _ => "më e madhja" }, RuleHow.Applied, new[] { F.Pick("SlabMidas", "Momenti që merret", ("më i madhi mes MIDAS-it dhe programit", "0"), ("vetëm MIDAS", "1"), ("vetëm programi", "2")), F.N("SlabMidasStrip", "Mesatarja: pjesa e dritës së vogël", "ln", 0, 1), F.Cm("SlabMidasWide", "por jo nën", 25, 300), F.N("RaftOver", "Radieri: tërmeti × γRd", "", 1, 2) },
            r => If(r.SlabMidasStrip > 0.5 || r.SlabMidasWide > 1500, "mesatarja shumë e gjerë e fsheh momentin te mbështetja") ?? If(r.RaftOver < 1.4, "EC8 4.4.2.6(8): 1.4 për themelet e përbashkëta") ?? If(r.SlabMidas == 2, "pa momentet e tërmetit te soletat"));
        yield return S("RS-19", "Plasaritja e soletave", "Me ngarkesat pothuajse të përhershme (G + ψ2·Q) plasaritja nuk kalon wk te hapësira, mbi mbështetjet, te konsoli dhe mbi kolonat e soletës pa trarë. Kur e kalon, programi shton hekur te rrjeta ose te shtesat. Soletat deri 20 cm e plotësojnë me hapin e shufrave (7.3.3(1)); ku as 0.7·Mcr nuk arrihet, betoni quhet i paplasaritur.", "EC2 7.3.1, 7.3.3(1), 7.3.4", r => r.SlabCrack <= 0 ? "nuk kontrollohet" : $"wk ≤ {Num.F(r.SlabCrack)} mm, mbi 20 cm", RuleHow.Checked,
            new[] { F.N("SlabCrack", "wk", "mm", 0, 0.4) }, r => If(r.SlabCrack <= 0, "plasaritja nuk kontrollohet") ?? If(r.SlabCrack > 0.3, "tabela 7.1N: 0.3 mm për XC2–XC4, 0.4 mm vetëm për ambient të thatë"), checks: new[] { "Plasaritja sipër", "Plasaritja poshtë" });
        yield return S("RS-20", "Shtesat ndërmjet shufrave", "Një ose dy shtesa për hap të rrjetës, vetëm aq sa nxënë: hapësira e lirë ≥ max(Ø; dg + 5 mm), si te RH-06. Kur diametrat e rrjetës nuk mjaftojnë ose nuk nxënë, provohen më të trashët; te soleta deri h/10.", "EC2 8.2(2)", r => r.ExtraDia.Length == 0 ? "vetëm Ø e rrjetës" : $"deri Ø{r.ExtraDia.Max()}", RuleHow.Checked,
            new[] { F.Dia("ExtraDia", "Diametrat më të trashë") }, checks: new[] { "Shtesat: hapësira" });
        yield return S("RS-21", "Shtesat: pak diametra në një fletë", "Shtesat e një shtrese (soletë, radier) bien në kaq diametra, që në kantier të mos ngatërrohen: më i madhi mbetet dhe të tjerat marrin diametrin tjetër më të trashë. Kur hekuri i shtresës do të rritej më shumë se kjo përqindje, lejohet një diametër më shumë.", "praktikë", r => r.ExtraDiaMax <= 0 ? "pa kufi" : $"{r.ExtraDiaMax} diametra, hekuri deri +{r.ExtraDiaMore * 100:0.#}%", RuleHow.Applied,
            new[] { F.Pick("ExtraDiaMax", "Diametra në një shtresë", ("1", "1"), ("2", "2"), ("3", "3"), ("pa kufi", "0")), F.Pct("ExtraDiaMore", "Hekuri rritet deri", 0, 30) });
        yield return S("RS-16", "Lidhjet e katit", "Që kati të mos shembet zinxhir: rreth perimetrit forcë ≥ max(10·l; 70 kN), brenda ≥ 20 kN/m në të dy drejtimet, kolonat e skajit të lidhura me katin (deri 150 kN). Zakonisht i mbulon hekuri vazhdues i trarëve dhe i soletës.", "EC2 9.10.2", _ => "≥ 70 kN; 20 kN/m", RuleHow.Manual);
    }

    static IEnumerable<RuleItem> JoistRules()
    {
        RuleItem V(string id, string title, string text, string clause, Func<Urim, string>? shown, RuleHow how, F[]? fields = null, Func<Urim, string?>? bad = null, string[]? checks = null) => new()
        { Id = id, Group = Joists, Title = title, Text = text, Clause = clause, Shown = shown, How = how, Fields = fields ?? Array.Empty<F>(), Bad = bad, In = Cat.Slab, Checks = checks ?? Array.Empty<string>() };
        yield return V("RV-01", "Përmasat e travetës", "Brinja ≥ max(8 cm; hapi/8) dhe blloku ≤ 52 cm. Lartësia përdoret kur modeli nuk e jep.", "NTC 4.1.9", r => $"{Cm(r.JoistRib)} + {Cm(r.JoistBlock)}, h = {Cm(r.JoistDepth)}", RuleHow.Checked,
            new[] { F.Cm("JoistRib", "Brinja", 6, 30), F.Cm("JoistBlock", "Blloku", 25, 80), F.Cm("JoistDepth", "Lartësia", 16, 60) },
            r => If(r.JoistRib < Math.Max(80, (r.JoistRib + r.JoistBlock) / 8), "brinja nën max(8 cm; hapi/8)") ?? If(r.JoistBlock > 520, "blloku > 52 cm"), new[] { "Brinja bw", "Blloku", "Interaksi", "Lartësia h" });
        yield return V("RV-02", "Shtresa mbi blloqe", "NTC: ≥ 4 cm, ≥ 5 cm në zonë sizmike, me rrjetë. EC8 e quan soletën diafragmë vetëm me shtresë ≥ 7 cm dhe rrjetë në të dy drejtimet; me 5 cm diafragma verifikohet më vete.", "NTC 4.1.9, EC8 5.10(1), (2)", r => Cm(r.JoistTopping), RuleHow.Checked, new[] { F.Cm("JoistTopping", "Shtresa", 3, 12) }, r => If(r.JoistTopping < 50, "≥ 5 cm në zonë sizmike"), new[] { "Shtresa e betonit" });
        yield return V("RV-03", "Hekuri i travetës", "Brinja derdhet në vend: 2 shufra poshtë dhe 2 sipër për travetë, këtu Ø më i vogël. Me tralicë: traveta vjen me hekurin e bazës nga prodhuesi dhe programi shton atë që mungon.", "", r => r.JoistPrecast ? $"{r.JoistBaseN}Ø{r.JoistBaseDia} të prodhuesit + shtesa" : $"2Ø{r.JoistRibDia} poshtë, 2Ø{r.JoistRibTopDia} sipër", RuleHow.Checked,
            new[] { F.Dia("JoistRibDia", "Ø poshtë"), F.Dia("JoistRibTopDia", "Ø sipër"), F.Flag("JoistPrecast", "Me tralicë"), F.N("JoistBaseN", "Copë të bazës", "copë", 1, 4), F.Dia("JoistBaseDia", "Ø i bazës"), F.Cm("JoistLattice", "Lartësia e tralicës", 8, 30) }, checks: new[] { "Poshtë X", "Poshtë Y", "Poshtë (", "Sipër X", "Sipër Y", "Sipër majtas", "Sipër djathtas", "Sipër te cepi i lirë", "Mbështetja e brinjëve" });
        yield return V("RV-07", "Stafat e brinjës", "Të mbyllura, me grepa 135°. Në dy drejtime një stafë për çdo bllok. Ku VEd > VRd,c, dendësohen vetë pranë mbështetjes (≤ 0.75d).", "EC2 6.2.3, 9.2.2", r => r.JoistPrecast ? "pa stafa (tralicë)" : $"StØ{r.JoistStirrupDia}/{Num.F(r.JoistStirrupSpacing / 10)}", RuleHow.Checked,
            new[] { F.Dia("JoistStirrupDia", "Ø"), F.Cm("JoistStirrupSpacing", "Hapi", 10, 40) }, checks: new[] { "Prerja X", "Prerja Y", "Prerja majtas", "Prerja djathtas" });
        yield return V("RV-08", "Brinja shpërndarëse dhe brezi i konsolës", "Shpërndarëse tërthor travetave me 4Ø12: 1 për dritë 4.5–6.5 m, 2 mbi 6.5 m. Në majën e konsolës brez me 3Ø12 poshtë dhe 3Ø12 sipër, StØ8/20.", "NTC 4.1.9", r => $"{Cm(r.JoistDistWidth)}; brezi {Cm(r.JoistTipBand)}", RuleHow.Applied,
            new[] { F.Cm("JoistDistWidth", "Gjerësia e shpërndarëses", 10, 50), F.Cm("JoistTipBand", "Brezi në majë (0 = pa)", 0, 60) });
        yield return V("RV-04", "Brezi i plotë pranë trarëve", "Ku nuk mjaftojnë as stafat (ose te traveta me tralicë, pa stafa, VEd ≤ VRd,c), blloqet hiqen dhe bëhet brez i plotë, i rrumbullakosur me këtë hap.", "EC2 6.2.2", r => $"hap {Cm(r.JoistBandStep)}", RuleHow.Checked, new[] { F.Cm("JoistBandStep", "Hapi i brezit", 5, 60) }, checks: new[] { "Prerja X", "Prerja Y", "Prerja majtas", "Prerja djathtas" });
        yield return V("RV-06", "Mbushja e blloqeve", "Polisteroli nuk peshon; tulla me vrima shton peshën e saj në ngarkesën e soletës. Te plani i strukturave mbushja zgjidhet edhe për çdo solet veç.", "", r => r.JoistBrick ? $"tullë, {r.JoistBrickG:0.#} kN/m³" : "polisterol", RuleHow.Applied, new[] { F.Flag("JoistBrick", "Tullë"), F.N("JoistBrickG", "Pesha e tullës", "kN/m³", 3, 14) });
        yield return V("RV-05", "Panelet bosh në plan", "Panel mes trarëve pa soletë në model vizatohet me traveta të kryqëzuara.", "", r => r.PlanEmptyPanelsJoist ? "traveta të kryqëzuara" : "bosh", RuleHow.Applied, new[] { F.Flag("PlanEmptyPanelsJoist", "Vizatohen me traveta") });
    }

    static IEnumerable<RuleItem> FoundRules()
    {
        RuleItem B(string id, string title, string text, string clause, Func<Urim, string>? shown, RuleHow how, F[]? fields = null, Func<Urim, string?>? bad = null, string[]? models = null, string[]? checks = null, Cat cat = Cat.Foundation) => new()
        { Id = id, Group = Found, Title = title, Text = text, Clause = clause, Shown = shown, How = how, Fields = fields ?? Array.Empty<F>(), Bad = bad, Models = models ?? Array.Empty<string>(), In = cat, Checks = checks ?? Array.Empty<string>() };
        yield return B("RB-01", "Toka", "σ e lejuar merret nga raporti gjeoteknik. σ = N në shfrytëzim / sipërfaqja; NEd kthehet në shfrytëzim me raportin këtu.", "EC7 6.5.2", r => $"≤ {Num.F(r.SoilAllow)} kN/m²", RuleHow.Checked,
            new[] { F.N("SoilAllow", "σ e lejuar", "kN/m²", 50, 1000), F.N("SlsFactor", "NEd / N", "", 1.2, 1.5), F.N("SoilWeight", "Dheu mbi themel", "kN/m³", 14, 24), F.Cm("GroundLevel", "Kuota e tokës", -1000, 1000) }, checks: new[] { "Presioni i tokës" });
        yield return B("RB-02", "Themeli i veçuar", "Hekuri poshtë në dy drejtime nga momenti te faqja e kolonës; prerja në d, shpimi pa stafa. Kur nuk del, rritet h. Kur ka rezultate nga MIDAS, themeli merr edhe momentin dhe prerjen e kolonës, me tërmetin × γRd·Ω.", "EC2 9.8.2, 6.2.2, 6.4.4(2); EC8 4.4.2.6", r => $"h ≥ {Cm(r.FootMinH)}", RuleHow.Checked, new[] { F.Cm("FootMinH", "Lartësia më e vogël", 25, 150), F.Pick("FootMoment", "Momenti i kolonës", ("nga MIDAS, te themeli dhe koka", "1"), ("vetëm N: momentin e mbajnë trarët lidhës", "0")) }, r => If(r.FootMoment == 0, "momenti i kolonës nuk kontrollohet te themeli: trarët lidhës duhen llogaritur për të"), models: new[] { "TH-01" }, checks: new[] { "As poshtë", "As tërthore", "Prerja në d", "Prerja te faqja", "Shpimi", "Fitilat", "Ankorimi i shufrave", "Paralajmërime" });
        yield return B("RB-03", "Rrjeta e themelit", "Diametrat dhe hapat e lejuar; EC2 kërkon Ø ≥ 8.", "EC2 9.8.2.1(1)", r => $"Ø{string.Join("/", r.FootDia)}, {Num.F(r.FootMinSpacing / 10)}–{Num.F(r.FootMaxSpacing / 10)} cm", RuleHow.Applied,
            new[] { F.Dia("FootDia", "Diametrat"), F.Cm("FootMinSpacing", "Hapi më i vogël", 7.5, 20), F.Cm("FootMaxSpacing", "Hapi më i madh", 10, 40) }, r => If(r.FootDia.Min() < 8, "Ø ≥ 8") ?? If(r.FootMinSpacing > r.FootMaxSpacing, "hapi min > max"));
        yield return B("RB-04", "Rrjeta sipër te themeli", "Kur themeli është i lartë ose ka tërheqje sipër.", "", r => $"h ≥ {Cm(r.FootTopFrom)}: Ø{r.FootTopDia}/{Num.F(r.FootTopSpacing / 10)}", RuleHow.Applied, new[] { F.Cm("FootTopFrom", "Kur h ≥", 40, 300), F.Dia("FootTopDia", "Ø"), F.Cm("FootTopSpacing", "Hapi", 10, 30) });
        yield return B("RB-05", "Themeli shirit", "Gjatësoret ≥ kjo pjesë e tërthoreve.", "EC2 9.3.1.1(2)", r => $"≥ {Pc(r.StripLongRatio)}", RuleHow.Applied, new[] { F.Pct("StripLongRatio", "Gjatësoret / tërthoret", 10, 100) }, r => If(r.StripLongRatio < 0.2, "nën 20%"));
        yield return B("RB-06", "Trarët lidhës", "bw ≥ 25 cm; h ≥ 40 cm deri 3 kate, ≥ 50 cm mbi 3; ρ ≥ 0.4% sipër dhe poshtë. Faqja e poshtme e traut lidhës nën majën e themelit, që të mos mbetet kolonë e shkurtër. Forca: 0.3, 0.4 ose 0.6 · (ag/g)·S·N sipas tokës.", "EC8 5.8.2(1)P, (3), (5), EC8-5 5.4.1.2", r => $"bw ≥ {Cm(r.TieMinB)}, ρ ≥ {Pc(r.TieRhoMin)}", RuleHow.Applied,
            new[] { F.Cm("TieMinB", "bw më e vogël", 20, 60), F.Pct("TieRhoMin", "ρ sipër / poshtë", 0.2, 2) }, r => If(r.TieMinB < 250, "bw < 25 cm") ?? If(r.TieRhoMin < 0.004, "ρ < 0.4%"));
        yield return B("RB-07", "Radieri", "Dy rrjeta me shtesa poshtë kolonave dhe sipër në hapësira. Kalorësit mbajnë rrjetën e sipërme.", "EC2 9.3, 6.4", r => (r.RaftMeshDia > 0 ? $"baza Ø{r.RaftMeshDia}/{Num.F(r.RaftMeshSpacing / 10)}" : $"Ø{string.Join("/", r.RaftDia)}") + $", kalorës 1/{Num.F(r.RaftChairArea)} m²", RuleHow.Checked,
            new[] { F.N("RaftMeshDia", "Rrjeta bazë Ø (0 = automatik)", "mm", 0, 32), F.Cm("RaftMeshSpacing", "Rrjeta bazë: hapi", 7.5, 30), F.Dia("RaftDia", "Diametrat"), F.N("RaftChairArea", "Një kalorës për", "m²", 0.25, 4), F.N("RaftExtraSheetMin", "Shtesat në fletë më vete nga (0 = kurrë)", "grupe", 0, 200), F.N("SoilNetMin", "Presioni neto ≥", "kN/m²", 20, 500), F.Cm("RaftOut", "Dalja jashtë murit", 0, 300) }, models: new[] { "SO-04" }, checks: new[] { "As poshtë", "As sipër", "Hapi poshtë", "Hapi sipër", "Shpimi ", "Rrjeta e poshtme" });
        yield return B("RB-08", "Gropa e ashensorit", "Zgara sipër e poshtë me U, anësoret me sythe. Anësoret kur modeli nuk i jep: 0 = sa fundi i gropës.", "", r => $"U çdo {Cm(r.PitSpacing)}", RuleHow.Applied,
            new[] { F.Cm("PitWall", "Anësoret (0 = si fundi)", 0, 150), F.Cm("PitSpacing", "Hapi i U-ve", 7.5, 25), F.Cm("PitLongSpacing", "Hapi i gjatësoreve", 7.5, 30), F.N("PitChairArea", "Një kalorës për", "m²", 0.25, 4) });
        yield return B("RB-09", "Ankerat e kolonës", "Dalin nga themeli me këmbë jashtë dhe l0 mbi të. Ø këtu vlen kur kolona nuk ka ende armim.", "EC2 8.4.4", r => $"Ø{r.FootStarterDia} kur s'dihet", RuleHow.Applied, new[] { F.Dia("FootStarterDia", "Ø i paracaktuar") }, models: new[] { "TH-01" });
        yield return B("RB-10", "Trarët e themelit", "T e përmbysur nën rreshtin e kolonave: skarë mbi tokë elastike (Winkler), ks × 0.5–2. Hekuri kryesor poshtë te kolonat dhe sipër në hapësira, ρ ≥ 0.4%; krahu si konsol nga faqja e brinjës. ks jepet nga raporti gjeoteknik.", "EC2 6.2.3(3), 9.2.1.1, EC8 5.8.2(5)", r => $"ks = {Num.F(r.SoilKs / 1000, "0.#")} MN/m³", RuleHow.Checked,
            new[] { F.N("SoilKs", "Koeficienti i tokës ks", "kN/m³", 2000, 200000) }, checks: new[] { "Shtypja e betonit nga prerja", "Momenti mbi tokë elastike" }, cat: Cat.Beam);
        yield return B("RB-11", "Plasaritja e radierit", "Me ngarkesat pothuajse të përhershme plasaritja nuk kalon wk. Kur e kalon, programi shton hekur te rrjeta dhe te shtesat. 0.3 mm në tokë të lagësht (XC2); 0.2 mm kur radieri mban ujin jashtë; 0 = pa këtë kontroll.", "EC2 7.3.1(5), 7.3.4", r => r.RaftCrack > 0 ? $"wk ≤ {Num.F(r.RaftCrack)} mm" : "pa kontroll", RuleHow.Checked,
            new[] { F.N("RaftCrack", "wk", "mm", 0, 0.4) }, r => If(r.RaftCrack <= 0, "plasaritja nuk kontrollohet") ?? If(r.RaftCrack > 0.3, "tabela 7.1N: 0.3 mm në XC2–XC4"), checks: new[] { "Plasaritja" });
        yield return B("RB-12", "Rrëshqitja e themelit", "Prerja e kolonës te këmba, me tërmetin × γRd·Ω, nuk e kalon fërkimin me tokën: H ≤ µ·(N + G) për çdo kombinim. Rezistenca e tokës anash nuk merret. Pjesën që mbetet e çojnë trarët lidhës te themelet e tjera dhe hekuri i tyre rritet; pa trarë lidhës themeli nuk kalon.", "EC7 6.5.3; EC8-5 5.4.1.1, 5.4.1.2", r => r.SoilFriction > 0 ? $"µ = {Num.F(r.SoilFriction, "0.00")}" : "pa kontroll", RuleHow.Checked,
            new[] { F.N("SoilFriction", "µ = tan δk / γ", "", 0, 0.7) }, r => If(r.SoilFriction <= 0, "rrëshqitja nuk kontrollohet") ?? If(r.SoilFriction > 0.5, "mbi 0.5 vetëm me provë nga raporti gjeoteknik"), checks: new[] { "Rrëshqitja" });
    }

    static IEnumerable<RuleItem> PileRules()
    {
        RuleItem P(string id, string title, string text, string clause, Func<Urim, string>? shown, RuleHow how, F[]? fields = null, Func<Urim, string?>? bad = null, string[]? models = null, string[]? checks = null) => new()
        { Id = id, Group = Piles, Title = title, Text = text, Clause = clause, Shown = shown, How = how, Fields = fields ?? Array.Empty<F>(), Bad = bad, Models = models ?? Array.Empty<string>(), In = Cat.Foundation, Checks = checks ?? Array.Empty<string>() };
        yield return P("RP-01", "Gjatësoret e pilotës", "≥ 6 shufra, Ø ≥ 16, hapësira e lirë ≤ 20 cm; As,min sipas prerjes: 0.5% deri 0.5 m², 0.25% nga 1 m².", "EC2 9.8.5(3), tab. 9.6N", r => $"≥ {r.PileMinBars}Ø{r.PileDia.Min()}", RuleHow.Checked,
            new[] { F.N("PileMinBars", "Copë", "copë", 4, 40), F.Dia("PileDia", "Diametrat"), F.Cm("PileClearMin", "Hapësira e lirë ≥", 5, 20), F.Cm("PileClearMax", "Hapësira e lirë ≤", 10, 40) },
            r => If(r.PileMinBars < 6, "nën 6 shufra") ?? If(r.PileDia.Min() < 16, "nën Ø16") ?? If(r.PileClearMax > 200, "hapësira > 20 cm"), new[] { "TH-02" }, new[] { "Gjatësoret" });
        yield return P("RP-02", "Mbulesa e kafazit", "≥ 5 cm deri D 60, ≥ 6 cm mbi të; 7.5 cm në tokë të butë dhe te CFA.", "EN 1536", r => Cm(r.PileCover), RuleHow.Applied, new[] { F.Cm("PileCover", "Mbulesa", 4, 12) }, r => If(r.PileCover < 60, "nën 6 cm"));
        yield return P("RP-03", "Zona e kokës së pilotës", "Të gjitha gjatësoret deri kaq herë D nën kokë; më poshtë vazhdon gjysma kur mjafton. Zona kritike 2D nën kokë, 3D kur pilota nuk projektohet sipas kapacitetit; edhe 2D nga secila anë ku toka ndryshon fort (G mbi 6 herë). ρ 0 = minimumi i EC2.", "EC8 5.8.4(1)P, (2)P", r => $"{Num.F(r.PileHeadZone)}·D, kritike {Num.F(r.PileCritZone)}·D", RuleHow.Applied,
            new[] { F.N("PileHeadZone", "Zona e plotë", "D", 3, 30), F.Pct("PileHeadRho", "ρ te koka (0 = EC2)", 0, 4), F.Pct("PileLowRho", "ρ poshtë (0 = EC2)", 0, 4), F.N("PileCritZone", "Zona kritike", "D", 1, 6) }, r => If(r.PileCritZone < 2, "zona kritike < 2D"), new[] { "TH-02" });
        yield return P("RP-04", "Spiralja dhe unazat", "Spirale e dendur në zonën kritike; unaza ngurtësuese brenda kafazit për ngritjen. Sipas D: Ø8 deri 60 cm, Ø10 deri 100 cm, pastaj Ø12.", "EC2 9.8.5, 9.5.3", r => $"≤ {Cm(r.PileSpiralMax)}, unazë çdo {Num.F(r.PileRingSpacing / 1000)} m", RuleHow.Applied,
            new[] { F.Pick("PileSpiralDia", "Ø i spirales", ("sipas D", "0"), ("8", "8"), ("10", "10"), ("12", "12"), ("14", "14"), ("16", "16")), F.Cm("PileSpiralMax", "Hapi jashtë zonës", 5, 40), F.Metre("PileRingSpacing", "Unazat çdo", 1, 4) }, models: new[] { "TH-02" });
        yield return P("RP-05", "Aftësia e pilotës së derdhur në vend", "γc rritet me kf kur pilota derdhet pa këmishë; llogaritja bëhet me D të zvogëluar.", "EC2 2.4.2.5, 2.3.4.2(2)", r => $"kf = {Num.F(r.PileKf)}", RuleHow.Checked, new[] { F.N("PileKf", "kf", "", 1, 1.2) }, checks: new[] { "NEd ≤ NRd" });
        yield return P("RP-06", "Koka: shtylla dhe tërheqëset", "Model shirita–tirantë: këndi i shtyllës ≥ vlera këtu, tërheqëset të përqendruara mbi pilotat. Kur këndi del më i vogël, rritet h.", "EC2 9.8.1, 6.5", r => $"θ ≥ {Num.F(r.CapThetaMin)}°, Ø{string.Join("/", r.CapDia)}", RuleHow.Checked,
            new[] { F.N("CapThetaMin", "θ më i vogël", "°", 35, 60), F.Dia("CapDia", "Tërheqëset"), F.N("CapBandWidth", "Gjerësia e brezit", "D", 1, 3), F.Cm("CapEdgeMin", "Dalja nga pilota", 10, 50) }, checks: new[] { "Këndi i shtyllës", "Nyjet", "Brezat" });
        yield return P("RP-07", "Koka: rrjetat dhe kurorat", "Rrjetë poshtë e sipër në U dhe stafa horizontale rreth kokës.", "EC2 9.8.1, 9.7", r => $"Ø{Num.F(r.CapMeshDia)}/{Num.F(r.CapMeshSpacing / 10)}, kurora Ø{Num.F(r.CapSideDia)}/{Num.F(r.CapSideSpacing / 10)}", RuleHow.Applied,
            new[] { F.Dia("CapMeshDia", "Rrjeta"), F.Cm("CapMeshSpacing", "Hapi i rrjetës", 7.5, 30), F.Dia("CapSideDia", "Kurora"), F.Cm("CapSideSpacing", "Hapi i kurorave", 7.5, 30) });
        yield return P("RP-08", "Pilota që vizatohet", "Aftësia vjen nga raporti gjeoteknik dhe është në shfrytëzim (G + Q). Numri i pilotave = N me peshën e kokës / aftësia. Susta te MIDAS = aftësia / ulja nën të.", "EC7 7.6.2, 7.6.4", r => $"{Num.F(r.PileCapacity)} kN, L = {Num.F(r.PileLength / 1000, "0.##")} m, {Num.F(r.PileSpacing)}·D", RuleHow.Checked,
            new[] { F.N("PileCapacity", "Aftësia", "kN", 50, 20000), F.Metre("PileLength", "Gjatësia", 3, 80), F.N("PileSpacing", "Largësia", "D", 2, 8), F.N("PileSettle", "Ulja nën aftësinë", "mm", 2, 100) }, r => If(r.PileSpacing < 2.5, "largësia < 2.5·D"), checks: new[] { "Aftësia e pilotës" });
    }

    static IEnumerable<RuleItem> OtherRules()
    {
        RuleItem O(string id, string title, string text, string clause, Func<Urim, string>? shown, RuleHow how, F[]? fields = null, Func<Urim, string?>? bad = null, Cat? cat = null, string[]? checks = null) => new()
        { Id = id, Group = Others, Title = title, Text = text, Clause = clause, Shown = shown, How = how, Fields = fields ?? Array.Empty<F>(), Bad = bad, In = cat, Checks = checks ?? Array.Empty<string>() };
        yield return O("RL-01", "Shkalla: ngarkesat", "Veshja në plan dhe ngarkesa e përkohshme: shkallë e përbashkët 4, brenda banesës 2.", "EC1 6.3.1", r => $"G2 {Num.F(r.StairFinish)}, Q {Num.F(r.StairLive)} kN/m²", RuleHow.Applied, new[] { F.N("StairFinish", "Veshja", "kN/m²", 0, 5), F.N("StairLive", "E përkohshme", "kN/m²", 1, 6) });
        yield return O("RL-02", "Shkalla: hekuri kryesor", "Poshtë përgjatë krahut; sipër te gjunjët dhe mbështetjet. Në gjurin e brendshëm hekuri nuk përkulet me qoshe nga jashtë, por kryqëzohet dhe ankorohet drejt.", "EC2 9.3.1", r => $"≥ Ø{Num.F(r.StairMinDia)}, sipër Ø{Num.F(r.StairTopMinDia)}/{Num.F(r.StairTopMaxSpacing / 10)}", RuleHow.Checked,
            new[] { F.Dia("StairMinDia", "Poshtë ≥"), F.Dia("StairTopMinDia", "Sipër ≥"), F.Cm("StairTopMaxSpacing", "Hapi sipër ≤", 7.5, 30) }, cat: Cat.Stair, checks: new[] { "As poshtë", "As,min poshtë", "As sipër", "Hapi i kryesoreve", "Gjunjët", "Trashësia e pllakës", "Ulja", "Prerja", "Mbështetja e krahut", "Shkalla e pa projektuar" });
        yield return O("RL-03", "Shkalla: shpërndarëset", "Tërthorja e krahut, ≥ 20% e kryesorit.", "EC2 9.3.1.1(2)", r => $"Ø{Num.F(r.StairDistDia)}/{Num.F(r.StairDistSpacing / 10)}, sipër /{Num.F(r.StairDistTopSpacing / 10)}", RuleHow.Checked,
            new[] { F.Dia("StairDistDia", "Ø"), F.Cm("StairDistSpacing", "Hapi poshtë", 7.5, 35), F.Cm("StairDistTopSpacing", "Hapi sipër", 7.5, 35) }, cat: Cat.Stair, checks: new[] { "Shpërndarëset" });
        yield return O("RL-12", "Shkalla helikoidale ose e kthyer", "Llogaritet me elementë të fundmë: përkulja, përdredhja dhe forcat në plan bashkë. Dy rrjeta me stafa të mbyllura. Muri që prek krahun anash e mban, me lidhëse që lihen kur derdhet muri; kur muri ka fugë ose është tulle, hiqe.", "EC2 6.1–6.3, 9.3", r => $"StØ{Num.F(r.StairLinkDia)}/{Num.F(r.StairLinkSpacing / 10)}{(r.StairWallHold ? ", muri anash e mban" : ", muri anash nuk e mban")}", RuleHow.Checked,
            new[] { F.Dia("StairLinkDia", "Stafat ≥"), F.Cm("StairLinkSpacing", "Hapi i stafave ≤", 7.5, 25), F.Flag("StairWallHold", "Muri anash mban krahun") }, cat: Cat.Stair, checks: new[] { "Skema e krahut", "Betoni në shtypje", "Përdredhja" });
        yield return O("RL-13", "Shkalla konsol, sharrë ose tërthore", "Konsol: çdo shkelës llogaritet veç, me ngarkesën e shpërndarë ose me një forcë te maja; stafat marrin prerjen dhe përdredhjen, muri merr momentin. Sharrë: pllakë e palosur, me stafa të mbyllura që kryqëzohen te çdo qoshe rreth 4 shufrave tërthore. Tërthore: pllaka punon nga muri në mur, me shufra U që lihen në mure.", "EC2 6.1–6.3, 7.4, 9.3; EC1 6.3.1.2", r => $"Qk {Num.F(r.StairPoint)} kN, qoshja {Num.F(100 * r.StairFoldEta)}%, Ø{Num.F(r.StairFoldDia)}", RuleHow.Checked,
            new[] { F.N("StairPoint", "Forca te maja e shkelësit", "kN", 1.5, 6), F.N("StairFoldEta", "Sharrë: qoshja mban momentin ×", "", 0.5, 1), F.Dia("StairFoldDia", "Sharrë: tërthoret te qoshet") }, r => If(r.StairPoint < 2, "EC1 kërkon Qk 2–4 kN") ?? If(r.StairFoldEta > 0.85, "qoshja me stafa rrallë mban mbi 85 %"), Cat.Stair,
            new[] { "Trashësia e shkelësit", "As sipër për shkelës", "Ankorimi në mur", "Prerja dhe përdredhja", "Muri: momenti nga shkelësit", "Hekuri te qoshja", "Shufrat tërthore te çdo qoshe", "Frekuenca f1", "As poshtë tërthor", "U-të", "Shufrat sipër: hapësira", "Hapi i stafave", "Pushimi: " });
        yield return O("RL-04", "Rampa: ngarkesat dhe pjerrësia", "Makina deri 3 t: 2.5 kN/m² (kat. F); deri 16 t: 5 (kat. G). Pjerrësia 15% në garazh publik, 20% në privat.", "EC1 6.3.3", r => $"Q {Num.F(r.RampLive)} kN/m², ≤ {Num.F(r.RampMaxSlope)}%", RuleHow.Checked,
            new[] { F.N("RampLive", "E përkohshme", "kN/m²", 1.5, 10), F.N("RampFinish", "Veshja", "kN/m²", 0, 5), F.N("RampMaxSlope", "Pjerrësia ≤", "%", 5, 30) }, r => If(r.RampLive < 1.5, "kat. F ≥ 1.5"), Cat.Slab, new[] { "Pjerrësia i" });
        yield return O("RL-09", "Rampa: kalimet dhe makina", "Kur pjerrësia kalon kufirin, skajet marrin gjysmën e pjerrësisë së mesit, që makina të mos prekë me fund te kurrizi dhe me parakolp te lugina. Makina kalohet mbi gjithë profilin në të dy drejtimet; mbi vijën e rrotave duhet lartësi e lirë.", "GaVO; AS/NZS 2890.1 (fundi 12 cm)", r => r.RampTransitions ? $"i/2 kur i > {Num.F(r.RampKink)}%, {Cm(r.RampTransLow)} poshtë, {Cm(r.RampTransHigh)} sipër" : "pa kalime", RuleHow.Checked,
            new[] { F.Flag("RampTransitions", "Kalime me gjysmë pjerrësi"), F.N("RampKink", "Thyerja pa kalim ≤", "%", 3, 15), F.Cm("RampTransLow", "Kalimi poshtë", 100, 600), F.Cm("RampTransHigh", "Kalimi sipër", 100, 600), F.Cm("RampCarBase", "Makina: baza", 220, 400), F.Cm("RampCarClear", "Makina: fundi mbi tokë", 8, 25),
                    F.Cm("RampCarFront", "Konsola para", 60, 130), F.Cm("RampCarRear", "Konsola pas", 60, 150), F.Cm("RampCarBumperFront", "Parakolpi para", 10, 35), F.Cm("RampCarBumperRear", "Parakolpi pas", 10, 40), F.Cm("RampCarGap", "Mbeten të lira ≥", 0, 10), F.Cm("RampHeadroom", "Lartësia e lirë ≥", 200, 450),
                    F.Cm("RampCarWidth", "Makina: gjerësia", 160, 230), F.Cm("RampCarTurn", "Makina: rrezja e kthesës (jashtë)", 500, 750), F.Cm("RampCarSide", "Kthesa: hapësira anësore", 10, 60) },
            r => If(!r.RampTransitions, "pa kalime makina prek kur i > 12–15 %") is { } w ? w : If(r.RampHeadroom < 2100, "lartësia < 2.10 m"), Cat.Slab, new[] { "Kalimet e pjerrësisë", "Makina te", "Lartësia e lirë", "Pjerrësia te rrota" });
        yield return O("RL-05", "Rampa: hekuri", "Rrjetë poshtë dhe sipër, mbulesa sipër plus thellësia e vijave kundër rrëshqitjes, çarjet sipas wk.", "EC2 9.3.1, 7.3", r => $"≥ Ø{Num.F(r.RampMinDia)}/{Num.F(r.RampMaxSpacing / 10)}, wk {Num.F(r.RampWk)} mm", RuleHow.Checked,
            new[] { F.Dia("RampMinDia", "Ø ≥"), F.Cm("RampMaxSpacing", "Hapi ≤", 7.5, 30), F.Flag("RampTopMesh", "Rrjetë sipër kudo"), F.Cm("RampCoverTop", "Mbulesa sipër", 2.5, 8), F.Cm("RampGroove", "Vijat", 0, 3), F.Cm("RampCoverBottom", "Mbulesa poshtë", 2, 8), F.N("RampWk", "wk", "mm", 0.1, 0.4) }, r => If(r.RampWk > 0.3, "wk > 0.3 mm"), Cat.Slab, new[] { "As,min", "Shpërndarëset", "Plasaritja wk", "Brezi i brendshëm", "Skaji i jashtëm", "Skaji pa mur", "Mbështetja e rampës", "Bashkimi i rampave", "Hapi te harku" });
        yield return O("RL-10", "Gropa: gërmimi", "Kontura e gropës del nga radieri me vendin e punës; fundi nën betonin e varfër. Llogaritja merr parasysh që gërmohet pak më poshtë se projekti.", "EC7 9.3.2.2", r => $"vendi i punës {Cm(r.DigSpace)}, +{Num.F(r.DigOver)}%", RuleHow.Applied,
            new[] { F.Cm("DigSpace", "Vendi i punës", 30, 300), F.Cm("DigLean", "Betoni i varfër", 0, 40), F.N("DigOver", "Tepërgërmimi (deri 50 cm)", "%", 0, 20) }, r => If(r.DigOver < 10, "EC7 kërkon 10 %"));
        yield return O("RL-11", "Gropa: muri dhe ankerat", "Momentet dhe zhvendosja me faza gërmimi, dheu si susta mes shtytjes aktive dhe pasive; ngulitja me ekuilibër kufi. Pilota e kafshuar duhet të mbetet e kafshuar edhe në fund, me gabimin e shpimit.", "EC7 9.5, 9.7, EN 1536, EN 1537", r => $"δ = {Num.F(r.DigDelta, "0.##")} φ, ≤ {Num.F(r.DigMoveNear)} mm te fqinji", RuleHow.Applied,
            new[] { F.N("DigDelta", "Fërkimi mur–dhe δ/φ", "", 0, 1), F.N("DigMoveNear", "Zhvendosja te fqinji ≤", "mm", 5, 50), F.N("DigFloorLoad", "Fqinji, për kat", "kN/m²", 5, 25), F.N("DigTol", "Gabimi i shpimit", "%", 0.2, 2), F.N("DigAnchorHole", "Vrima e ankerit", "mm", 100, 250), F.Flag("DigBerlinConcrete", "Berlinez: betoni nën gropë") });
        yield return O("RL-06", "Pishina: papërshkueshmëria", "Klasa 1: çarjet e kufizuara sipas presionit të ujit. Klasa 2: pa çarje që kalojnë tej. Çarjet e hershme llogariten nga rritja e temperaturës T1.", "EN 1992-3 7.3.1", r => $"klasa {r.PoolTightness}", RuleHow.Checked,
            new[] { F.Pick("PoolTightness", "Klasa", ("1", "1"), ("2", "2")), F.N("PoolT1Thin", "T1, mur ≤ 30 cm", "°C", 5, 50), F.N("PoolT1Thick", "T1, mur ≤ 40 cm", "°C", 5, 60) }, cat: Cat.Slab, checks: new[] { "Plasaritja nga" });
        yield return O("RL-07", "Pishina: hekuri dhe mbulesat", "Shufra të holla dhe të dendura; mbulesa më e madhe nga uji.", "EC2 4.4.1", r => $"≥ Ø{Num.F(r.PoolMinDia)}/{Num.F(r.PoolMaxSpacing / 10)}, c {Num.F(r.PoolCoverWater / 10)} cm", RuleHow.Checked,
            new[] { F.Dia("PoolMinDia", "Ø ≥"), F.Cm("PoolMaxSpacing", "Hapi ≤", 7.5, 25), F.Cm("PoolCoverWater", "Mbulesa nga uji", 3, 8), F.Cm("PoolCoverEarth", "Mbulesa nga dheu", 2.5, 8), F.Cm("PoolCoverBottom", "Mbulesa e fundit", 3, 8) }, r => If(r.PoolCoverWater < 50, "nga uji me klor (XD2) ≥ 5 cm"), Cat.Slab, new[] { "Vertikalet nga", "Horizontalet ≥", "Fundi:" });
        yield return O("RL-08", "Pishina: gjeometria dhe ngarkesat", "Lartësia e lirë mbi ujë, trashja e qosheve, kunja me shirit uji dhe mbingarkesa rreth saj.", "", r => $"kunja {Cm(r.PoolKicker)}, qoshja {Cm(r.PoolHaunch)}", RuleHow.Checked,
            new[] { F.Cm("PoolFreeboard", "Mbi ujë", 0, 50), F.Cm("PoolHaunch", "Qoshja", 0, 50), F.Cm("PoolKicker", "Kunja", 5, 30), F.N("PoolSurcharge", "Mbingarkesa", "kN/m²", 0, 30) }, cat: Cat.Slab, checks: new[] { "Trashësia e murit hw", "Trashësia e fundit hb", "Fundi i varur", "Pishina e pa projektuar" });
    }

    static IEnumerable<RuleItem> SheetRules()
    {
        RuleItem X(string id, string title, string text, Func<Urim, string>? shown, F[]? fields = null) => new()
        { Id = id, Group = SheetsG, Title = title, Text = text, Shown = shown, Fields = fields ?? Array.Empty<F>() };
        yield return X("RF-01", "Madhësia e fletës", "Fleta më e vogël ku hyn përmbajtja: A3 → A2 → A1 → A0. Planet, soletat, themelet dhe trarët horizontale; kolonat, muret dhe kafazet vertikale.", _ => "më e vogla që mjafton");
        yield return X("RF-02", "Shkalla e planeve", "Planet e strukturave gjithmonë në këtë shkallë; më e vogël vetëm kur plani nuk nxë as në A0.", r => $"1:{r.PlanScale}", new[] { F.Pick("PlanScale", "Shkalla 1:", ("1:50", "50"), ("1:75", "75"), ("1:100", "100"), ("1:150", "150"), ("1:200", "200")) });
        yield return X("RF-03", "Kuotat e jashtme", "Zinxhiri i parë i kuotave fillon kaq larg objektit.", r => Num.F(r.PlanDimOffset / 1000) + " m", new[] { F.Metre("PlanDimOffset", "Nga objekti", 0.5, 6) });
        yield return X("RF-04", "Prerjet e çdo kati", "Një prerje për çdo kat, edhe kur përsëritet. \"Jo\" = katet e njëjta bashkohen.", r => $"kolonat {(r.ColumnSectionEveryStorey ? "po" : "jo")}, muret {(r.WallSectionEveryStorey ? "po" : "jo")}",
            new[] { F.Flag("ColumnSectionEveryStorey", "Kolonat"), F.Flag("WallSectionEveryStorey", "Muret") });
        yield return X("RF-05", "Fleta e trarëve", "Vetëm A2 horizontale ose A1: trarët e vegjël bashkë sa të mbushet fleta (kur A2 mbetet gjysmë bosh, disa trarë bashkë në A1), trau i gjatë vazhdon në fletën tjetër; trarët identikë në akse dhe kate të ndryshme vizatohen një herë, me numrin e copave. Deri kaq hapësira në një rresht; pjesa tjetër në rreshtin poshtë.", r => $"{r.BeamSheetMin.Replace("A2H", "A2")} – {r.BeamSheetMax.Replace("A2H", "A2")}, {r.BeamRowSpans} akse në rresht",
            new[] { F.Pick("BeamSheetMin", "Formati më i vogël", ("A2 horizontale", "A2H"), ("A1", "A1")), F.Pick("BeamSheetMax", "Formati më i madh", ("A2 horizontale", "A2H"), ("A1", "A1"), ("A0", "A0")), F.N("BeamRowSpans", "Hapësira në rresht", "akse", 1, 6) });
        yield return X("RF-09", "Fleta e kolonave dhe e mureve", "A2 vertikale: kolona e lartë ka fletën e vet, kolonat e vogla (pak kate) rrinë bashkë, njëra nën tjetrën, secila me prerjet, tabelën dhe vendndodhjen e vet. Njësoj muret e një kafazi: bashkë sa mbushet fleta.", r => r.ColumnsTogether ? "bashkë sa mbushet fleta" : "çdo tip në fletën e vet", new[] { F.Flag("ColumnsTogether", "Bashkë sa mbushet fleta") });
        yield return X("RF-10", "Fleta e soletës te kati me traveta", "Kur soleta e plotë është vetëm një rrip (pranë shkallës, ballkoni) dhe hekurat janë pak, drejtimet X dhe Y të një shtrese dalin në të njëjtin plan, që fleta të mos mbetet bosh. 0 = gjithmonë plan më vete.", r => r.SlabOnePlan > 0 ? $"bashkë deri {r.SlabOnePlan} grupe" : "gjithmonë veç", new[] { F.N("SlabOnePlan", "Deri në", "grupe", 0, 40) });
        yield return X("RF-06", "Kafazi i ashensorit", "Skicat e hekurave rreth prerjes, pranë vendit ku vihen (Objekti D).", r => r.WallCoreAround ? "rreth prerjes" : "nën prerje", new[] { F.Flag("WallCoreAround", "Rreth prerjes") });
        yield return X("RF-07", "Tabela e hekurit", "Kolona me kodin e formës BS 8666, për porosi jashtë vendit.", r => r.ShapeCodes ? "me kodin e formës" : "pa kodin e formës", new[] { F.Flag("ShapeCodes", "Kodi i formës") });
        yield return X("RF-08", "Betoni monolit", "Trarët, soletat, kolonat dhe muret dalin si një beton, pa vija ndarëse mes tyre. Vendndodhja rri gjithmonë poshtë djathtas; asnjë shkrim nuk bie mbi tjetrin.", _ => "gjithmonë");
    }
}
