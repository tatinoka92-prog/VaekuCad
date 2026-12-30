using System.Text.Json;
using Vk.Core.Analysis;
using Vk.Core.Rules;

namespace Vk.Core.Sources;

/// <summary>Një tabelë për MIDAS: rruga e API-së, trupi JSON dhe hapi ku bën pjesë për ecurinë te dritarja.</summary>
public sealed record MidasTable(string Path, string Step, int Count, string Json);

/// <summary>
/// Modeli analitik si tabela të MIDAS Gen NX (API v1, njësitë kN dhe m), në rendin që i kërkon programi: materialet dhe seksionet para
/// elementeve, elementet para ngarkesave. Boshtet lokale janë ato që <see cref="MidasSource"/> pret kur i lexon forcat mbrapsht.
/// </summary>
public static class MidasExport
{
    public const string Props = "Materialet, seksionet", Nodes = "Nyjet", Bars = "Kolonat, trarët", Plates = "Muret, soletat", Bounds = "Mbështetjet, lidhjet", LoadsStep = "Ngarkesat", Quake = "Sizmika, kombinimet";
    public static readonly string[] Steps = { Props, Nodes, Bars, Plates, Bounds, LoadsStep, Quake };
    /// <summary>Sa rreshta shkojnë në një kërkesë: tabelat e mëdha ndahen që programi të mos presë gjatë një përgjigje.</summary>
    const int Chunk = 4000;
    const double G = 9.806;
    /// <summary>MIDAS Gen NX nuk pranon më shumë se 16 shkronja te emri i materialit; i njëjti kufi mbahet për çdo emër që dërgohet.</summary>
    public const int MaxName = 16;

    /// <summary>Emri siç e pranon MIDAS: pa ë dhe ç, deri <see cref="MaxName"/> shkronja, i ndryshëm nga ata që janë te <paramref name="used"/>.</summary>
    internal static string Name(string text, HashSet<string> used)
    {
        var sb = new System.Text.StringBuilder(); foreach (var c in text.Replace('ë', 'e').Replace('Ë', 'E').Replace('ç', 'c').Replace('Ç', 'C').Normalize(System.Text.NormalizationForm.FormD)) if (c is >= ' ' and <= '~') sb.Append(c); else if (c == '×') sb.Append('x'); else if (c == 'Ø') sb.Append('D');
        string s = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), " +", " ").Trim(); if (s.Length == 0) s = "-"; string Cut(string x, int n) => (x.Length <= n ? x : x[..n]).TrimEnd();
        string r = Cut(s, MaxName); for (int i = 2; !used.Add(r); i++) r = Cut(s, MaxName - 1 - i.ToString().Length) + "~" + i; return r;
    }

    static readonly JsonSerializerOptions Opt = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static List<MidasTable> Tables(StructModel m, Urim r)
    {
        var res = new List<MidasTable>(); double cr = m.Options.Cracked;
        void Put(string name, string step, IEnumerable<(int Id, object Row)> rows) { foreach (var c in rows.Chunk(Chunk)) res.Add(new("/db/" + (name == "ESSF" ? "essf" : name), step, c.Length, JsonSerializer.Serialize(new { Assign = c.ToDictionary(x => x.Id.ToString(), x => x.Row) }, Opt))); }
        static object D(params (string K, object? V)[] l) => l.Where(x => x.V is not null).ToDictionary(x => x.K, x => x.V!);
        static double R(double v, int n = 5) => Math.Round(v, n) is var x && x == 0 ? 0 : x;
        object[] Items(IEnumerable<object> l) => l.ToArray();

        Put("UNIT", Props, new[] { (1, D(("FORCE", "KN"), ("DIST", "M"), ("HEAT", "KJ"), ("TEMPER", "C"))) });
        // SMASS 2 = masa vetëm sipas X dhe Y: me masë vertikale lëkundjet e soletave zinin format dhe masa modale nuk arrinte 90 % (EC8 4.3.3.3.1(3))
        Put("STYP", Props, new[] { (1, D(("STYP", 0), ("MASS", 1), ("bSELFWEIGHT", true), ("SMASS", 2), ("GRAV", G), ("TEMP", 0), ("bALIGNBEAM", false), ("bALIGNSLAB", false), ("bROTRIGID", false))) });

        // shufrat marrin betonin nga biblioteka (që MIDAS t'i projektojë), pllakat një material me E të plasaritur
        int nm = m.Materials.Count; var plateMat = m.Plates.Select(p => p.Mat).ToHashSet(); var barMat = m.Bars.Select(b => b.Mat).ToHashSet();
        var mats = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var secs = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var thks = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var tiers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Put("MATL", Props, m.Materials.Where(x => barMat.Contains(x.Id)).Select(x => (x.Id, D(("TYPE", "CONC"), ("NAME", Name(x.Class, mats)), ("DAMP_RAT", 0.05), ("PARAM", new[] { D(("P_TYPE", 1), ("STANDARD", "EN04(RC)"), ("CODE", ""), ("DB", x.Class)) }))))
            .Concat(m.Materials.Where(x => plateMat.Contains(x.Id)).Select(x => (nm + x.Id, D(("TYPE", "CONC"), ("NAME", Name($"{x.Class} {(x.Gamma > 0 ? "pllaka" : "traveta")}", mats)), ("DAMP_RAT", 0.05), ("PARAM", new[] { D(("P_TYPE", 2), ("ELAST", R(x.E * 1000 * cr, 0)), ("POISN", 0.2), ("THERMAL", 1e-5), ("DEN", x.Gamma), ("MASS", R(x.Gamma / G, 6))) }))))));
        Put("SECT", Props, m.Sections.Select(s => (s.Id, D(("SECTTYPE", "DBUSER"), ("SECT_NAME", Name(s.Name, secs)), ("SECT_BEFORE", D(("SHAPE", s.Round ? "SR" : "SB"), ("DATATYPE", 2), ("SECT_I", D(("vSIZE", s.Round ? new[] { R(s.H / 1000) } : new[] { R(s.H / 1000), R(s.B / 1000) }))),
            ("OFFSET_PT", "CC"), ("OFFSET_CENTER", 0), ("USER_OFFSET_REF", 0), ("HORZ_OFFSET_OPT", 0), ("USERDEF_OFFSET_YI", 0), ("USERDEF_OFFSET_YJ", 0), ("VERT_OFFSET_OPT", 0), ("USERDEF_OFFSET_ZI", 0), ("USERDEF_OFFSET_ZJ", 0), ("USE_SHEAR_DEFORM", true), ("USE_WARPING_EFFECT", false)))))));
        Put("THIK", Props, m.Thicknesses.Select(t => (t.Id, D(("NAME", Name(t.Name, thks)), ("TYPE", "VALUE"), ("bINOUT", false), ("T_IN", R(t.T / 1000)), ("T_OUT", R(t.T / 1000)), ("OFFSET", 0), ("O_VALUE", 0)))));

        Put("NODE", Nodes, m.Nodes.Select(n => (n.Id, D(("X", R(n.P.X / 1000)), ("Y", R(n.P.Y / 1000)), ("Z", R(n.P.Z / 1000))))));
        Put("ELEM", Bars, m.Bars.Select(b => (b.Id, D(("TYPE", "BEAM"), ("MATL", b.Mat), ("SECT", b.Sec), ("NODE", new[] { b.A, b.B }), ("ANGLE", b.Angle), ("STYPE", 0)))));
        Put("ELEM", Plates, m.Plates.Select(p => (p.Id, D(("TYPE", "PLATE"), ("MATL", nm + p.Mat), ("SECT", p.Thk), ("NODE", p.N), ("ANGLE", 0), ("STYPE", 3)))));

        // radieri: susta vertikale; në plan nuk rrëshqet
        Put("CONS", Bounds, m.Fixed.Select(n => (n, "1111110")).Concat(m.Springs.Keys.Concat(m.Held).OrderBy(n => n).Select(n => (n, "1100010"))).Select(x => (x.n, D(("ITEMS", Items(new[] { D(("ID", 1), ("CONSTRAINT", x.Item2 + (x.Item2.Length < 7 ? "0" : "")), ("GROUP_NAME", "")) }))))));
        Put("NSPR", Bounds, m.Springs.OrderBy(x => x.Key).Select(x => (x.Key, D(("ITEMS", Items(new[] { D(("ID", 1), ("TYPE", "LINEAR"), ("GROUP_NAME", ""), ("SDR", new[] { 0, 0, x.Value, 0, 0, 0 }), ("F_S", new[] { false, false, false, false, false, false }), ("DAMPING", false)) }))))));
        Put("RIGD", Bounds, m.Rigids.Select(x => (x.Master, D(("ITEMS", Items(new[] { D(("ID", 1), ("GROUP_NAME", ""), ("DOF", 111111), ("S_NODE", x.Slaves)) }))))));
        Put("ESSF", Bounds, m.Bars.Select(b => (b.Id, D(("ITEMS", Items(new[] { D(("ID", 1), ("AREA_SF", 1), ("ASY_SF", cr), ("ASZ_SF", cr), ("IXX_SF", cr), ("IYY_SF", cr), ("IZZ_SF", cr), ("WGT_SF", b.Weight), ("GROUP_NAME", "")) }))))));

        int k = 1; Put("STLD", LoadsStep, m.Cases.Select(c => (k++, D(("NO", k - 1), ("NAME", c.Name), ("TYPE", c.Type), ("DESC", c.Desc)))).ToList());
        Put("BODF", LoadsStep, new[] { (1, D(("LCNAME", "G1"), ("GROUP_NAME", ""), ("FV", new[] { 0, 0, -1 }))) });
        Put("CNLD", LoadsStep, m.NodeLoads.GroupBy(x => x.Key.Node).OrderBy(g => g.Key).Select(g => (g.Key, D(("ITEMS", Items(g.OrderBy(x => x.Key.Case, StringComparer.Ordinal).Select((x, i) => D(("ID", i + 1), ("LCNAME", x.Key.Case), ("GROUP_NAME", ""), ("FX", R(x.Value.X)), ("FY", R(x.Value.Y)), ("FZ", R(x.Value.Z)), ("MX", 0), ("MY", 0), ("MZ", 0)))))))));
        Put("PRES", LoadsStep, m.PlateLoads.GroupBy(x => x.Plate).OrderBy(g => g.Key).Select(g => (g.Key, D(("ITEMS", Items(g.Select((x, i) => D(("ID", i + 1), ("LCNAME", x.Case), ("GROUP_NAME", ""), ("CMD", "PRES"), ("ELEM_TYPE", "PLATE"), ("FACE_EDGE_TYPE", "FACE"), ("DIRECTION", "GZ"), ("VECTORS", new[] { 1, 0, 0 }), ("FORCES", new[] { R(-x.P), 0, 0, 0, 0 })))))))));

        // masat: betoni nga pesha vetjake, të tjerat nga ngarkesat me ψ2 (EC8 3.2.4)
        var mass = m.Cases.Where(c => c.Type is "D" or "L" && c.Psi2 > 0).ToList();
        Put("LTOM", Quake, new[] { (1, D(("DIR", "XY"), ("bNODAL", true), ("bBEAM", true), ("bFLOOR", true), ("bPRES", true), ("GRAV", G), ("vLC", Items(mass.Where(c => c.Name != "G1" || m.NodeLoads.Keys.Any(x => x.Case == "G1") || m.PlateLoads.Any(x => x.Case == "G1")).Select(c => D(("LCNAME", c.Name), ("FACTOR", c.Psi2))))))) });
        if (m.Spectrum.Count > 0)
        {
            Put("EIGV", Quake, new[] { (1, D(("TYPE", "LANCZOS"), ("iFREQ", Math.Max(1, Math.Min(Math.Clamp(3 * m.Stories.Count, 12, 60), 2 * (m.Nodes.Count - m.Fixed.Count - m.Springs.Count)))), ("bMINMAX", false), ("FRMIN", 0), ("FRMAX", 0), ("bSTRUM", false))) });
            Put("SPFC", Quake, new[] { (1, D(("NAME", "EC8"), ("iTYPE", 1), ("iMETHOD", 0), ("SCALE", 1), ("GRAV", G), ("DRATIO", 0.05), ("DESC", $"EC8 tip 1, toka {r.GroundType}, ag={r.SeismicAg}g, q={r.SpectrumQ}, gI={r.ImportanceI}"), ("aFUNC", Items(m.Spectrum.Select(x => D(("PERIOD", x.T), ("VALUE", x.Sd))))))) });
            Put("SPLC", Quake, new[] { ("EX", R(m.Axis, 2)), ("EY", R(m.Axis + 90, 2)) }.Select((x, i) => (i + 1, D(("NAME", x.Item1), ("DIR", "XY"), ("ANGLE", x.Item2), ("SCALE", 1), ("PMFT", 1), ("INTERP", "LINEAR"), ("aFUNCNAME", new[] { "EC8" }), ("DESC", ""), ("bDAMP", false), ("bCDAMP", false), ("COMTYPE", "CQC"), ("bADDSIGN", false), ("iSIGNTYPE", 0), ("bMODE", false)))));
        }
        string Anal(string n) => n is "EX" or "EY" ? "RS" : m.Combos.Any(c => c.Name == n) ? "CB" : "ST"; int q = 1;
        foreach (string t in new[] { "LCOM-GEN", "LCOM-CONC" }) { q = 1; Put(t, Quake, m.Combos.Where(c => t == "LCOM-GEN" || c.Kind != "MBESHTJELLESE").Select(c => (q++, D(("NAME", t == "LCOM-GEN" ? c.Name : "c" + c.Name), ("ACTIVE", t == "LCOM-GEN" ? "ACTIVE" : c.Kind == "SGJP" ? "SERVICE" : "STRENGTH"), ("iTYPE", c.Kind == "MBESHTJELLESE" ? 1 : 0), ("DESC", c.Kind), ("vCOMB", Items(c.Parts.Select(x => D(("ANAL", Anal(x.Case)), ("LCNAME", x.Case), ("FACTOR", R(x.F, 4))))))))).ToList()); }
        k = 1; Put("STOR", Quake, m.Stories.Select(s => (k++, D(("STORY_NAME", Name(s.Name.Length > 0 ? s.Name : $"Z{s.Z / 1000:0.00}", tiers)), ("STORY_LEVEL", R(s.Z / 1000)), ("bFLOOR_DIAPHRAGM", false),
            // MIDAS e refuzon tabelën ("Wrong Field") kur mungon qoftë një nga fushat e erës dhe të sizmikës; ne i dërgojmë ato si ngarkesa më vete
            ("WIND_FLOOR_WIDTH_X", 0), ("WIND_FLOOR_WIDTH_Y", 0), ("WIND_CENTER_X", 0), ("WIND_CENTER_Y", 0), ("WIND_ECCENT_X", 0), ("WIND_ECCENT_Y", 0), ("SEIS_ACC_ECCENT_X", 0), ("SEIS_ACC_ECCENT_Y", 0),
            ("SEIS_INHERENT_ECCENT_X", 0), ("SEIS_INHERENT_ECCENT_Y", 0), ("SEIS_TORSIONAL_AMP_FACTOR_X", 1), ("SEIS_TORSIONAL_AMP_FACTOR_Y", 1)))).ToList());
        return res.Where(t => t.Count > 0).ToList();
    }
}
