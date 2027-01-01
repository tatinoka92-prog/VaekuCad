using System.Globalization;
using System.Text.Json;
using Vk.Core.Analysis;
using Vk.Core.Checks;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Edit;

using Drawing = Vk.Core.Drawing.Drawing;

/// <summary>Lloji i fushës në panel: përcakton kontrollin (lista Ø, numër, rrjetë Ø/hap, stafa Ø/kritike/mesi).</summary>
public enum FieldKind { Bars, Dia, Count, Mesh, Stirrups, Choice, Spacing }

/// <summary>Një rresht i panelit: vlera e pluginit (Auto), vlera aktuale dhe nëse është ndryshuar me dorë.</summary>
public sealed class EditField
{
    public string Key { get; init; } = "";
    public string Label { get; set; } = "";
    /// <summary>Emri i shkurtër te ikona dhe te paneli; bosh = sipas çelësit.</summary>
    public string Name { get; init; } = "";
    public string Group { get; set; } = "";
    public FieldKind Kind { get; init; }
    public string Auto { get; set; } = "";
    public string Value { get; set; } = "";
    public bool Manual { get; set; }
    public string Hint { get; init; } = "";
    /// <summary>Zgjedhjet e listës (Ø ose shtrirja).</summary>
    public List<string> Options { get; } = new();
    /// <summary>Hekuri që duhet dhe ai i vendosur (mm²/m), për çdo pjesë të elementit (krahët e shkallës); bosh = nuk llogaritet.</summary>
    public List<EditNeed> As { get; } = new();
}

/// <summary>Një pjesë e elementit: hekuri i saj, As që duhet dhe As që ka (mm²/m).</summary>
public sealed record EditNeed(string Where, string Text, double Need, double Have, string Unit = "mm²/m");

/// <summary>
/// Një pikë e vizatimit që ndryshon një gjatësi të panelit: vendi dhe drejtimi (mm letre) ku rritet, vlera e tanishme dhe kufijtë (cm), dhe sa cm bën
/// një mm letre.
/// </summary>
public sealed record EditHandle(string Key, string Name, P2 At, P2 Dir, double Value, double PerMm, double Min, double Max);

/// <summary>Gjendja që shfaq paneli: titulli, fushat, kontrollet dhe pamja (prerja) e elementit me armimin aktual.</summary>
public sealed class EditView
{
    public string Ref { get; init; } = "";
    public string Kind { get; init; } = "";
    public string Id { get; init; } = "";
    public string Title { get; set; } = "";
    public string Where { get; set; } = "";
    public string Section { get; set; } = "";
    public List<EditField> Fields { get; } = new();
    public List<CheckLine> Checks { get; } = new();
    public List<string> Notes { get; } = new();
    /// <summary>Hekurat e vizatuar me dorë që i përkasin elementit (rresht për hekur).</summary>
    public List<string> Drawn { get; } = new();
    public Drawing Preview { get; set; } = new("pamja");
    /// <summary>Shkalla e pamjes (1:n), që paneli të vizatojë në përmasë të saktë.</summary>
    public int PreviewScale { get; set; } = 20;
    /// <summary>Kolonat: të dhënat e panelit të dritares së komponentëve (kartat).</summary>
    public ColumnPanelData? Column { get; set; }
    /// <summary>Skeda "Armimi": vizatimi i shtruar gjerë (<see cref="Preview"/> është shtylla e ngushtë e panelit); null = i njëjti.</summary>
    public Drawing? Wide { get; set; }
    /// <summary>Pikat që tërhiqen me maus te <see cref="Wide"/>: secila ndryshon një fushë.</summary>
    public List<EditHandle> Handles { get; } = new();
    /// <summary>Pesha e hekurit (kg) të një elementi; 0 = nuk tregohet.</summary>
    public double Kg { get; set; }
    public bool Pass => Checks.All(c => c.Ok);
    /// <summary>Kolonë, tra ose mur pa forca nga analiza (p.sh. sapo i vizatuar): armimi është minimali i rregullave, kontrollet nuk thonë se mjafton për ngarkesat.</summary>
    public bool NoForces { get; init; }
    public const string NoForcesText = "armim minimal, pa forca nga analiza";
    public bool HasManual => Fields.Any(f => f.Manual);
    public string Verdict => Checks.Count == 0 ? "—" : Pass ? "KALON" : "NUK KALON";
}

/// <summary>
/// Redaktori live i armimit: hapet nga shenja e elementit (Prim.Ref, "kolonë:id", "tra:id", "mur:id", "soletë:id", "themel:id"),
/// tregon armimin që zgjodhi pluginu dhe, kur projektuesi ndryshon diçka, e rillogarit në një kopje të projektit (kontrollet dhe
/// prerja ndryshojnë menjëherë). <see cref="EditSession.Commit"/> i shkruan ndryshimet te <see cref="VkProject.Manual"/>.
/// </summary>
public static class RebarEditor
{
    public static readonly string[] Kinds = { ColumnDetailer.Kind, BeamDetailer.Kind, WallDetailer.Kind, SlabDesign.Kind, Footings.Kind, StairDesign.Kind, RampDesign.Kind, PoolDesign.Kind, JoistDesign.Kind, PitDesign.Kind, PileDesign.Kind, CapDesign.Kind };

    /// <summary>"kolonë:C12|PERDHE@20" → (kolonë, C12, PERDHE, 20).</summary>
    public static (string Kind, string Id, string Level, int Scale)? Parse(string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference)) return null;
        string s = reference.Trim();
        int sc = 0;
        int at = s.LastIndexOf('@');
        if (at > 0) { int.TryParse(s[(at + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out sc); s = s[..at]; }
        string lev = "";
        int bar = s.IndexOf('|');
        if (bar > 0) { lev = s[(bar + 1)..]; s = s[..bar]; }
        int c = s.IndexOf(':');
        if (c <= 0 || c == s.Length - 1) return null;
        return (s[..c], s[(c + 1)..], lev, sc);
    }

    /// <summary>Hap redaktorin për elementin; null kur shenja nuk njihet ose elementi nuk redaktohet.</summary>
    /// <param name="type">Ndryshimi vlen për gjithë tipin (dritarja e komponentëve: rreshti i listës është tipi), përveç kur zgjidhet ndryshe.</param>
    /// <param name="carry">Kolonat: ndryshimet e paruajtura të kateve të tjera (<see cref="EditSession.Carry"/>).</param>
    /// <param name="bench">Armimi ndryshohet te skeda "Armimi" (soletat): paneli i vjetër nuk duket, ndaj nuk llogaritet.</param>
    public static EditSession? Open(VkProject live, Urim r, string reference, bool type = false, ColumnCarry? carry = null, bool bench = false)
    {
        if (Parse(reference) is not { } q || !Kinds.Contains(q.Kind)) return null;
        if (!live.Elements.Any(e => e.Id == q.Id)) return null;
        // rampa me disa soleta: ndryshimet ruhen te e para, cilado që klikohet
        string id = q.Kind == RampDesign.Kind ? RampDesign.Shapes(live, r).FirstOrDefault(c => c.Ids.Contains(q.Id))?.Id ?? q.Id : q.Id;
        var s = new EditSession(live, r, q.Kind, id, reference, type, q.Level, q.Kind == ColumnDetailer.Kind ? carry : null, bench && q.Kind == SlabDesign.Kind);
        return s.Valid ? s : null;
    }

    /// <summary>
    /// Kopje e plotë e projektit (JSON) me fushat që nuk ruhen: roli i themeleve, forcat e MIDAS-it për trarët dhe themelet, vlerësimi nga ngarkesat
    /// vertikale. Pa to elementi i hapur te dritarja do të armohej me kërkesa të tjera nga ato të fletëve.
    /// </summary>
    /// <param name="chosen">Edhe armimi i zgjedhur nga llogaritja e fundit (lista e dritares e lexon prej saj).</param>
    public static VkProject Clone(VkProject p, bool chosen = false)
    {
        var c = JsonSerializer.Deserialize<VkProject>(JsonSerializer.Serialize(p, VkJson.Options), VkJson.Options)!;
        for (int i = 0; i < p.Elements.Count && i < c.Elements.Count; i++)
        {
            c.Elements[i].Role = p.Elements[i].Role;
            c.Elements[i].Req = p.Elements[i].Req?.Clone(false); c.Elements[i].Ground = p.Elements[i].Ground; c.Elements[i].Gravity = p.Elements[i].Gravity;
            c.Elements[i].MidasReq = p.Elements[i].MidasReq; c.Elements[i].Aside = p.Elements[i].Aside?.ToList();
            // boshti i harkut dhe emri i shufrës me dorë nuk shkruhen te skedari: pa to muri me hark do të vizatohej sipas kordës
            var from = p.Elements[i].Rebar; var to = c.Elements[i].Rebar; for (int k = 0; k < from.Count && k < to.Count; k++) { to[k].Axis = from[k].Axis; to[k].AxisStep = from[k].AxisStep; to[k].Bar = from[k].Bar; }
        }
        c.Manual = p.Manual.Clone(); c.Results = p.Results; c.GravityForces = p.GravityForces;
        // tipat e përbashkët (kolonat dhe trarët e njëjtë): pa ta elementi i hapur do të armohej vetëm me forcat e veta, ndryshe nga fletët
        foreach (var (k, v) in p.ColumnShare) c.ColumnShare[k] = v; foreach (var (k, v) in p.BeamKin) c.BeamKin[k] = v; foreach (var (k, v) in p.BeamEase) c.BeamEase[k] = v;
        if (chosen) foreach (var kv in p.Chosen) c.Chosen[kv.Key] = new Dictionary<string, string>(kv.Value);
        return c;
    }
}

/// <summary>
/// Ndryshimet e paruajtura të një kolone kur paneli kalon nga një kat te tjetri: të gjitha specifikimet me dorë të akseve <paramref name="Axes"/>
/// (jo vetëm të katit të hapur). Ruhen bashkë me "Ruaj ndryshimet".
/// </summary>
public sealed record ColumnCarry(List<string> Axes, List<ManualSpec> Specs)
{
    /// <summary>"Gjithë tipi" ishte zgjedhur: mbetet i zgjedhur edhe te kati tjetër.</summary>
    public bool Whole { get; init; }
}

public sealed class EditSession
{
    readonly VkProject live;
    readonly ColumnCarry? carry;
    readonly Urim r;
    public string Kind { get; }
    public string Id { get; }
    public string Ref { get; }
    internal bool Valid { get; private set; } = true;

    /// <summary>Çelësi i ndryshimeve (linja e trarit, muri, kolona → aksi).</summary>
    string key = "";
    /// <summary>Kolonat: aksi dhe kati (ManualSpec).</summary>
    string grid = "", level = "";
    /// <summary>Kolonat: katet ngjitur me të njëjtin seksion dhe akset e kolonave të tipit (K1 te A/1, A/4 …).</summary>
    List<string> sameLevels = new(), typeAxes = new();
    /// <summary>Kolonat: të gjitha katet e kolonës (ndarja e një ndryshimi "të gjitha katet").</summary>
    List<string> allLevels = new();
    string typeMark = "";
    Dictionary<string, string> auto = new();
    /// <summary>Sa elemente kishte tipi para ndryshimit (themelet e grupuara).</summary>
    bool withoutOwnPass;
    /// <summary>Ndryshimet e tanishme të panelit (pa u zbatuar ende te projekti).</summary>
    public Dictionary<string, string> Values { get; } = new();
    public EditView View { get; private set; } = new();
    /// <summary>
    /// Kopja e projektit me ndryshimet e tanishme të panelit (pa u zbatuar): dritarja e komponentëve ndërton prej saj
    /// fletën live.
    /// </summary>
    public VkProject Current => current ?? live;
    /// <summary>Projekti para ndryshimeve të paruajtura.</summary>
    public VkProject Live => live;
    VkProject? current;

    /// <summary>Zgjedhja e parë te "Zbato te": gjithë tipi (dritarja) ose vetëm elementi (klikimi në vizatim).</summary>
    readonly bool typeFirst;
    /// <summary>Paneli i soletës me traveta ("" = gjithë soleta) dhe sa panele ka soleta.</summary>
    readonly string part = "";
    int parts;
    /// <summary>I njëjti panel te katet e tjera të fletës (travetat).</summary>
    List<string> twins = new();

    /// <summary>Vetëm mbajtësja e ndryshimeve të skedës "Armimi", pa llogaritur panelin.</summary>
    readonly bool bench;

    internal EditSession(VkProject live, Urim r, string kind, string id, string reference, bool type = false, string part = "", ColumnCarry? carry = null, bool bench = false)
    {
        this.bench = bench;
        this.carry = carry; this.live = live; this.r = r.For(live.Info); Kind = kind; Id = id; Ref = reference; typeFirst = type;
        if (kind == JoistDesign.Kind) this.part = part;
        // vlerat e pluginit: pa ndryshimet e këtij elementi
        var a = Evaluate(new Dictionary<string, string>(), withoutOwn: true);
        if (a is null) { Valid = false; return; }
        auto = a.Value.Chosen;
        foreach (var kv in Existing()) Values[kv.Key] = kv.Value;
        if (this.carry is { Whole: true } && typeAxes.Count > 1) Values[TypeKey] = TypeAllLabel;
        if (Typed(kind) && free is { Count: > 1 } && HasOwnManual()) { alone = LiveType().Count == 1; if (alone && typeFirst) Values[Scope] = GroupOne; else if (!alone) allLabel = ""; }
        // pa ndryshime me dorë për këtë element: kalimi i parë është vetë gjendja e projektit (një llogaritje, jo dy)
        if (Values.Count == 0 && !HasOwnManual()) { current = lastEval; Fill(a.Value); }
        else Refresh();
    }

    /// <summary>A ka projekti ndryshime me dorë për këtë element (kolona: për katin e hapur).</summary>
    bool HasOwnManual()
    {
        var was = Basis(); var m = was.Clone();
        Write(m, new Dictionary<string, string>());
        return JsonSerializer.Serialize(m, VkJson.Options) != JsonSerializer.Serialize(was, VkJson.Options);
    }

    VkProject? lastEval;
    /// <summary>Kolonat: vendi i kolonës (vetëm ajo riarmohet në panel).</summary>
    P2? stackAt;

    /// <summary>Katet e tjera të kolonës me ndryshime të paruajtura (null = asnjë).</summary>
    public ColumnCarry? Pending => carry;
    /// <summary>Ndryshimet me dorë të projektit bashkë me ato të paruajtura të kateve të tjera.</summary>
    ManualFile Basis() { if (carry is null) return live.Manual; var m = live.Manual.Clone(); PutCarry(m); return m; }
    void PutCarry(ManualFile m)
    {
        if (carry is null || Kind != ColumnDetailer.Kind) return; Detach(m, carry.Axes.ToHashSet(), _ => true); m.Columns.AddRange(carry.Specs.Select(Copy));
    }
    static ManualSpec Copy(ManualSpec c) => JsonSerializer.Deserialize<ManualSpec>(JsonSerializer.Serialize(c, VkJson.Options), VkJson.Options)!;
    /// <summary>
    /// Kolonat: gjendja e tanishme e gjithë kolonës (ky kat dhe të tjerët), për ta vazhduar te një kat tjetër pa e ruajtur projektin.
    /// </summary>
    public ColumnCarry? Carry()
    {
        if (Kind != ColumnDetailer.Kind) return null; var m = Basis().Clone(); Write(m, Values); PutCopies(m);
        var axes = (carry?.Axes ?? new List<string>()).Append(grid).ToHashSet(); bool whole = Values.TryGetValue(TypeKey, out var t) && t.StartsWith(TypeAll); if (whole) axes.UnionWith(typeAxes); axes.UnionWith(ColumnCopy.Axes(Values));
        var specs = new List<ManualSpec>();
        foreach (var c in m.Columns) { var who = Who(c).Where(axes.Contains).ToList(); if (who.Count == 0) continue; var k = Copy(c); k.Target = who[0]; k.Locations = who.Skip(1).ToList(); specs.Add(k); }
        return new ColumnCarry(axes.OrderBy(a => a, NaturalComparer.Instance).ToList(), specs) { Whole = whole };
    }

    /// <summary>Ndryshon një vlerë dhe rillogarit (bosh = kthehet te vlera e pluginit).</summary>
    public EditView Set(string field, string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !Meta(field) && auto.TryGetValue(field, out var av) && Same(av, value) && !Led(Kind, field, Values, auto)) Values.Remove(field);
        else Values[field] = value.Trim();
        return Refresh();
    }

    /// <summary>
    /// Programi e zgjedh këtë fushë sipas një tjetre që është ndryshuar me dorë (shpërndarëset e shkallës nga kryesoret): edhe vlera që programi kishte
    /// në fillim është atëherë zgjedhje e përdoruesit.
    /// </summary>
    internal static bool Led(string kind, string field, IDictionary<string, string> values, IReadOnlyDictionary<string, string> auto) =>
        kind == StairDesign.Kind && StairDesign.Follows.TryGetValue(field, out var by) && values.TryGetValue(by, out var v) && !string.IsNullOrWhiteSpace(v) && !(auto.TryGetValue(by, out var a) && Same(a, v));

    public EditView Update(IDictionary<string, string> values)
    {
        Values.Clear();
        foreach (var kv in values)
            if (!string.IsNullOrWhiteSpace(kv.Value) && (Meta(kv.Key) || !auto.TryGetValue(kv.Key, out var av) || !Same(av, kv.Value) || Led(Kind, kv.Key, values, auto)))
                Values[kv.Key] = kv.Value.Trim();
        return Refresh();
    }

    /// <summary>Kthen elementin (kolonën me të gjitha katet) te armimi i pluginit (heq ndryshimet me dorë nga projekti).</summary>
    public EditView Reset()
    {
        Values.Clear();
        Write(live.Manual, new Dictionary<string, string> { [Scope] = ColAll });
        return Refresh();
    }

    /// <summary>Shkruan ndryshimet te projekti (ManualFile) dhe rigjeneron armimin e projektit.</summary>
    public void Commit(List<string>? log = null)
    {
        Write(live.Manual, Values); PutCopies(live.Manual);
        log ??= new List<string>();
        Redetail(live, log);
    }

    /// <summary>
    /// Shkruan vlerat e panelit te një projekt tjetër (projekti i vërtetë, kur paneli punon mbi një kopje të tij) dhe riarmon
    /// vetëm atë që preket: kolonën (ose gjithë tipin), muret. Kthen elementet që duhen rikontrolluar (null = gjithë lloji).
    /// </summary>
    public ISet<string>? ApplyTo(VkProject target, List<string>? log = null)
    {
        log ??= new List<string>();
        PutCarry(target.Manual); Write(target.Manual, Values); PutCopies(target.Manual); PutHand(target.Manual);
        if (Kind != ColumnDetailer.Kind) { Redetail(target, log); return null; }
        var copied = ColumnCopy.Axes(Values); bool type = Values.TryGetValue(TypeKey, out var t) && t.StartsWith(TypeAll) || carry is { Axes.Count: > 1 } || copied.Count > 0 || TypeTouched(target);
        var rr = r.For(target.Info);
        if (type)
        {
            ColumnDetailer.Run(target, r, log, target.Manual); BeamDetailer.Again(target, r, log);
            var axes = typeAxes.Concat(carry?.Axes ?? new List<string>()).Concat(copied).ToHashSet();
            return Columns.Stacks(target, rr).Where(s => axes.Contains(s.Where)).SelectMany(s => s.Storeys).Select(x => x.Col.Id).ToHashSet();
        }
        ColumnDetailer.Run(target, r, log, target.Manual, stackAt); BeamDetailer.Again(target, r, log);
        return Columns.Stacks(target, rr).Where(s => stackAt is { } a && (s.At - a).Len < 1).SelectMany(s => s.Storeys).Select(x => x.Col.Id).ToHashSet();
    }

    /// <summary>Trarët: shufrat dhe stafat e vizatuara te "Armimi", pa u ruajtur ende (një hyrje për çdo tra; bosh = si i ka programi). null = pa ndryshime.</summary>
    public List<HandBeam>? Hand { get; private set; }
    public EditView SetHand(List<HandBeam>? hand) { Hand = hand; return Refresh(); }
    /// <summary>Muret: armimi me dorë kat për kat i vizatuar te "Armimi", pa u ruajtur ende.</summary>
    public List<HandWall>? HandWalls { get; private set; }
    public EditView SetWalls(List<HandWall>? hand) { HandWalls = hand; return Refresh(); }
    /// <summary>Soletat: rrjetat dhe grupet e shufrave me dorë të katit të hapur te "Armimi", pa u ruajtur ende.</summary>
    public List<HandSlab>? HandSlabs { get; private set; }
    public EditView SetSlabs(List<HandSlab>? hand) { HandSlabs = hand; return Refresh(); }
    void PutHand(ManualFile m)
    {
        // rrjetat e vëna dikur nga paneli (vk_manual "soletë") janë brenda të dhënave të reja: hyrja e vjetër hiqet
        if (HandSlabs is not null && Kind == SlabDesign.Kind) { var own = HandSlabs.Select(h => h.Key).ToHashSet(); m.Slabs.RemoveAll(s => own.Contains(s.Key)); m.Slabs.AddRange(HandSlabs.Where(h => !h.Blank).Select(h => h.Copy())); foreach (var k in own) m.Set(SlabDesign.Kind, k, new Dictionary<string, string>(), ""); }
        if (HandWalls is not null && Kind == WallDetailer.Kind) { var own = HandWalls.Select(h => h.Key).ToHashSet(); m.Walls.RemoveAll(w => own.Contains(w.Key)); m.Walls.AddRange(HandWalls.Where(h => !h.Empty).Select(h => h.Copy())); }
        if (Hand is null || Kind != BeamDetailer.Kind) return; var keys = Hand.Select(h => h.Key).ToHashSet();
        m.Beams.RemoveAll(b => keys.Contains(b.Key)); m.Beams.AddRange(Hand.Where(h => !h.Blank).Select(h => h.Copy()));
    }

    /// <summary>A ka specifikime të tipit (me akse të tjera) që përfshijnë këtë kolonë – ndryshimi prek edhe ato.</summary>
    bool TypeTouched(VkProject p) => p.Manual.Columns.Any(c => c.Locations.Count > 0 && Who(c).Contains(grid)) ||
                                     live.Manual.Columns.Any(c => c.Locations.Count > 0 && Who(c).Contains(grid));

    public const string Scope = "shtrirja";
    /// <summary>Kolonat: ndryshimi vlen vetëm për këtë kolonë ose për gjithë tipin (të gjitha kolonat K1).</summary>
    public const string TypeKey = "tipi";
    /// <summary>Fushat që nuk janë armim: ku zbatohet ndryshimi.</summary>
    public static bool Meta(string key) => key is Scope or TypeKey or CopyKey;
    /// <summary>Kolonat: akset e kolonave të tjera që marrin të njëjtin armim ("Kopjo armimin te…"), të ndara me "|".</summary>
    public const string CopyKey = "kopjo te";
    /// <summary>Vlerat e pluginit (pa ndryshimet e panelit).</summary>
    public IReadOnlyDictionary<string, string> Auto => auto;
    /// <summary>Kolonat: akset e tipit (për "Zbato te të gjitha").</summary>
    public IReadOnlyList<string> TypeAxes => typeAxes;
    public string TypeMark => typeMark;
    public IReadOnlyList<string> SameLevels => sameLevels;
    /// <summary>Specifikimi me dorë i kolonës nga vlerat e tanishme të panelit (null kur nuk ka).</summary>
    public ManualSpec? ColumnSpec => Kind == ColumnDetailer.Kind ? ToSpec(Values.Where(x => !Meta(x.Key)).ToDictionary(x => x.Key, x => x.Value), level) : null;

    static bool Same(string a, string b) => Norm(a) == Norm(b);
    static string Norm(string s) => s.Replace(" ", "").Replace("ø", "Ø").Replace("φ", "Ø").Replace("X", "x").Replace("×", "x").ToUpperInvariant();

    EditView Refresh()
    {
        var res = Evaluate(Values, withoutOwn: false);
        if (res is null) return View;
        return Fill(res.Value);
    }

    EditView Fill((EditView View, Dictionary<string, string> Chosen) res)
    {
        View = res.View;
        foreach (var f in View.Fields)
        {
            f.Auto = Meta(f.Key) ? f.Options.FirstOrDefault() ?? "" : auto.GetValueOrDefault(f.Key, "");
            f.Manual = !Meta(f.Key) && Values.ContainsKey(f.Key);
            f.Value = Values.TryGetValue(f.Key, out var v) ? v : Meta(f.Key) ? f.Auto : res.Chosen.GetValueOrDefault(f.Key, f.Auto);
        }
        return View;
    }

    // ============================================================ ManualFile

    /// <summary>Ndryshimet që ka tashmë projekti për këtë element.</summary>
    IReadOnlyDictionary<string, string> Existing()
    {
        if (Kind == ColumnDetailer.Kind)
        {
            var man = Basis(); var sp = man.Columns.LastOrDefault(c => Who(c).Contains(grid) && (c.Level == level || c.Level == "*"));
            var d = new Dictionary<string, string>();
            if (sp is null) return d;
            if (sp.Long.Length > 0) d["gjatësor"] = sp.Long;
            if (sp.Stirrups.Length > 0) d["stafat"] = sp.Stirrups;
            if (sp.SLap > 0) d["hapi mbivendosje"] = Num.F(sp.SLap / 10, "0.#");
            if (sp.STop > 0) d["hapi lart"] = Num.F(sp.STop / 10, "0.#");
            if (sp.Ties.Length > 0) d["forma"] = sp.Ties;
            if (sp.LapDia > 0) d["mbivendosja"] = $"{sp.LapDia}Ø";
            if (sp.Section.Length > 0) d["seksioni"] = sp.Section;
            if (sp.LegsB > 0) d["këmbë b"] = sp.LegsB.ToString();
            if (sp.LegsH > 0) d["këmbë h"] = sp.LegsH.ToString();
            if (sp.Bars.Length > 0) d[ColumnHand.KeyBars] = sp.Bars;
            if (sp.Hoops.Length > 0) d[ColumnHand.KeyTies] = sp.Hoops;
            if (sp.ZoneBot > 0) d[ColumnHand.KeyBot] = Num.F(sp.ZoneBot / 10, "0.#");
            if (sp.ZoneTop > 0) d[ColumnHand.KeyTop] = Num.F(sp.ZoneTop / 10, "0.#");
            // këmba dhe maja vlejnë për gjithë kolonën: nga cilido kat
            var all = man.Columns.Where(c => Who(c).Contains(grid)).ToList();
            if (all.LastOrDefault(c => c.Foot.Length > 0) is { } f) d["te themeli"] = f.Foot;
            if (all.LastOrDefault(c => c.Top.Length > 0) is { } t) d["te maja"] = t.Top;
            var same = man.Columns.Where(c => Who(c).Contains(grid) && sameLevels.Contains(c.Level)).Select(c => c.Level).Distinct().Count();
            d[Scope] = sp.Level == "*" ? ColAll : sameLevels.Count > 1 && same == sameLevels.Count ? ColSame : ColOne;
            if (typeAxes.Count > 1 && typeAxes.All(a => Who(sp).Contains(a))) d[TypeKey] = TypeAllLabel;
            return d;
        }
        if (Kind == StairDesign.Kind && Mine is { } here && StairDesign.OwnKey(live.Manual, key, here.Flights) is { } own)
        {
            var d = live.Manual.Get(Kind, own).Where(x => x.Key != StairDesign.KeyAuto).ToDictionary(x => x.Key, x => x.Value); if (storeys!.Count > 1 || others) d[Scope] = StoreyOne + here.Name; return d;
        }
        return live.Manual.Get(Kind, key);
    }

    /// <summary>Shkallët: katet që ka rreshti i hapur (emri dhe krahët), dhe a ka marka edhe kate të tjera.</summary>
    List<(string Name, List<string> Flights)>? storeys; bool others;
    public const string StoreyOne = "vetëm ";
    /// <summary>Kati i elementit të hapur.</summary>
    (string Name, List<string> Flights)? Mine => storeys?.Cast<(string Name, List<string> Flights)?>().FirstOrDefault(s => s!.Value.Flights.Contains(Id)) ?? (storeys is { Count: > 0 } l ? l[0] : null);
    /// <summary>Kati i vetëm ku vlen ndryshimi; null = të gjitha.</summary>
    (string Name, List<string> Flights)? OnlyAt(IDictionary<string, string> v) => v.TryGetValue(Scope, out var s) && s.StartsWith(StoreyOne) && storeys?.FindIndex(x => x.Name == s[StoreyOne.Length..]) is int i and >= 0 ? storeys[i] : null;
    /// <summary>Shkallët: një krah i katit që tregon paneli.</summary>
    public string? StoreyFlight => Kind == StairDesign.Kind ? (OnlyAt(Values) ?? Mine)?.Flights.FirstOrDefault() : null;

    public const string ColOne = "vetëm ky kat", ColSame = "katet me të njëjtin seksion", ColAll = "të gjitha katet";
    public const string TypeOne = "vetëm kjo kolonë", TypeAll = "i gjithë tipi";
    string TypeAllLabel => $"{TypeAll} {typeMark} ({typeAxes.Count} kolona)";

    static List<string> Who(ManualSpec c) => new List<string> { c.Target }.Concat(c.Locations).Distinct().ToList();

    internal static ManualSpec? ToSpec(IReadOnlyDictionary<string, string> v, string lev)
    {
        if (v.Count == 0) return null;
        static double Mm(string s) => double.TryParse(s.Replace("cm", "").Replace(',', '.').Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x) && x > 0 ? (x <= 50 ? x * 10 : x) : 0;
        static double Cm(string s) => double.TryParse(s.Replace(',', '.').Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x) && x is > 0 and < 2000 ? x * 10 : 0;
        static int Dia(string s) => int.TryParse(new string(s.Where(char.IsDigit).ToArray()), out var x) ? x : 0;
        return new ManualSpec
        {
            Level = lev, Long = v.GetValueOrDefault("gjatësor", ""), Stirrups = v.GetValueOrDefault("stafat", ""),
            SLap = Mm(v.GetValueOrDefault("hapi mbivendosje", "")), STop = Mm(v.GetValueOrDefault("hapi lart", "")),
            Ties = v.GetValueOrDefault("forma", ""), LapDia = Dia(v.GetValueOrDefault("mbivendosja", "")),
            Foot = v.GetValueOrDefault("te themeli", ""), Top = v.GetValueOrDefault("te maja", ""),
            Section = v.GetValueOrDefault("seksioni", "").Replace(" ", "").Replace("×", "x"),
            LegsB = Dia(v.GetValueOrDefault("këmbë b", "")), LegsH = Dia(v.GetValueOrDefault("këmbë h", "")),
            Bars = v.GetValueOrDefault(ColumnHand.KeyBars, ""), Hoops = v.GetValueOrDefault(ColumnHand.KeyTies, ""),
            ZoneBot = Cm(v.GetValueOrDefault(ColumnHand.KeyBot, "")), ZoneTop = Cm(v.GetValueOrDefault(ColumnHand.KeyTop, "")),
        };
    }

    /// <summary>Heq akset nga specifikimet e kateve që përputhen (një specifikim i tipit ndahet për akset e tjera).</summary>
    static void Detach(ManualFile m, ISet<string> axes, Func<ManualSpec, bool> lev)
    {
        for (int i = 0; i < m.Columns.Count; i++)
        {
            var c = m.Columns[i];
            if (!lev(c)) continue;
            var who = Who(c);
            if (!who.Any(axes.Contains)) continue;
            var rest = who.Where(w => !axes.Contains(w)).ToList();
            if (rest.Count == 0) { m.Columns.RemoveAt(i--); continue; }
            var k = JsonSerializer.Deserialize<ManualSpec>(JsonSerializer.Serialize(c, VkJson.Options), VkJson.Options)!;
            k.Target = rest[0]; k.Locations = rest.Skip(1).ToList();
            m.Columns[i] = k;
        }
    }

    /// <summary>Ndryshimi "të gjitha katet" ndahet në një specifikim për çdo kat, që një kat të ndryshojë ose të kthehet më vete.</summary>
    void SplitAllFloors(ManualFile m, ISet<string> axes) => SplitAllFloors(m, axes, allLevels);
    static void SplitAllFloors(ManualFile m, ISet<string> axes, IReadOnlyList<string> allLevels)
    {
        var all = m.Columns.Where(c => c.Level == "*" && Who(c).Any(axes.Contains)).ToList();
        if (all.Count == 0 || allLevels.Count == 0) return;
        foreach (var c in all)
        {
            var mine = Who(c).Where(axes.Contains).ToList();
            foreach (var lv in allLevels)
            {
                var k = JsonSerializer.Deserialize<ManualSpec>(JsonSerializer.Serialize(c, VkJson.Options), VkJson.Options)!;
                k.Level = lv; k.Target = mine[0]; k.Locations = mine.Skip(1).ToList();
                m.Columns.Insert(m.Columns.IndexOf(c), k);
            }
        }
        Detach(m, axes, c => c.Level == "*");
    }

    /// <summary>"Kopjo armimin te…": katet ku vlen ndryshimi, siç dolën te modeli i armuar me vlerat e tanishme, vihen te kolonat e zgjedhura.</summary>
    void PutCopies(ManualFile m)
    {
        if (Kind != ColumnDetailer.Kind || ColumnCopy.Axes(Values) is not { Count: > 0 } to) return; var p = Current; var rr = r.For(p.Info); if (Columns.Stacks(p, rr).FirstOrDefault(x => x.Storeys.Any(t => t.Col.Id == Id)) is not { } s) return;
        string scope = Values.GetValueOrDefault(Scope, ""); CopyTo(m, live, rr, to, s.Storeys.Where(t => scope == ColAll || t.BaseName == level || scope == ColSame && sameLevels.Contains(t.BaseName)).Select(t => ColumnCopy.Spec(p, rr, s, t)).ToList());
    }
    /// <summary>Vë specifikimet e kateve te kolonat <paramref name="to"/>; ndryshimet e tyre te katet e tjera mbeten.</summary>
    internal static void CopyTo(ManualFile m, VkProject live, Urim rr, IReadOnlyList<string> to, IReadOnlyList<ManualSpec> specs)
    {
        if (to.Count == 0 || specs.Count == 0) return; var axes = to.ToHashSet(); var levels = specs.Select(k => k.Level).ToHashSet();
        SplitAllFloors(m, axes, Columns.Stacks(live, rr).Where(s => axes.Contains(s.Where)).SelectMany(s => s.Storeys).Select(x => x.BaseName).Distinct().ToList());
        // këmba dhe maja e shufrave i takojnë çdo kolone vetë: një zgjedhje e saj me dorë mbetet
        var ends = m.Columns.Where(c => levels.Contains(c.Level) && c.Foot.Length + c.Top.Length > 0).SelectMany(c => Who(c).Where(axes.Contains).Select(a => (Axis: a, c.Level, c.Foot, c.Top))).ToList();
        Detach(m, axes, c => levels.Contains(c.Level));
        foreach (var sp in specs)
            foreach (var g in to.GroupBy(a => ends.LastOrDefault(e => e.Axis == a && e.Level == sp.Level) is { Axis: not null } e ? (e.Foot, e.Top) : ("", ""))) { var k = Copy(sp); (k.Foot, k.Top) = g.Key; var who = g.ToList(); k.Target = who[0]; k.Locations = who.Skip(1).ToList(); m.Columns.Add(k); }
        m.Stamp(live, rr);
    }

    public const string GroupOne = "vetëm ky element"; const string GroupAll = "i gjithë tipi";

    /// <summary>Shkruan vlerat te skedari i ndryshimeve (bosh = i fshin).</summary>
    void Write(ManualFile m, IDictionary<string, string> values)
    {
        var v = values.Where(x => !Meta(x.Key)).ToDictionary(x => x.Key, x => x.Value);
        string scope = values.TryGetValue(Scope, out var sc) ? sc : "";
        if (Kind == ColumnDetailer.Kind)
        {
            bool type = values.TryGetValue(TypeKey, out var tv) && tv.StartsWith(TypeAll) && typeAxes.Count > 0;
            var axes = (type ? typeAxes : new List<string> { grid }).ToHashSet();
            axes.Add(grid);
            // vetëm katet e zgjedhura, edhe kur vlerat kthehen te plugini: ndryshimet e kateve të tjera mbeten
            var levels = scope == ColAll ? null
                       : scope == ColSame && sameLevels.Count > 0 ? sameLevels : new List<string> { level };
            if (levels is not null) SplitAllFloors(m, axes);
            Detach(m, axes, c => levels is null || levels.Contains(c.Level));
            if (v.Count == 0) return;
            var others = axes.Where(a => a != grid).OrderBy(a => a, NaturalComparer.Instance).ToList();
            foreach (var lv in levels ?? new List<string> { "*" })
            {
                var spec = ToSpec(v, lv)!;
                spec.Target = grid; spec.Locations = others;
                m.Columns.Add(spec);
            }
            m.Stamp(live, r.For(live.Info));
            return;
        }
        if (Kind == StairDesign.Kind)
        {
            var only = OnlyAt(values); var at = only ?? Mine;
            if (at is { } a) foreach (var f in a.Flights) m.Set(Kind, StairDesign.Key(key, f), new Dictionary<string, string>(), Ref);
            if (only is null) { m.Set(Kind, key, v, Ref); return; }
            // vetëm ky kat: pa vlera të vetat ndjek markën, ndaj "si programi" shënohet kur marka ka vlera me dorë
            if (v.Count == 0 && m.Get(Kind, key).Count > 0) v[StairDesign.KeyAuto] = "po";
            m.Set(Kind, StairDesign.Key(key, only.Value.Flights[0]), v, Ref); return;
        }
        var keys = scope.StartsWith(GroupAll) || typeFirst && scope.Length == 0 ? GroupKeys() : new List<string> { key };
        if (!keys.Contains(key)) keys.Add(key);
        if (Kind == JoistDesign.Kind)
        {
            keys = keys.Concat(twins).Distinct().ToList();
            // ndryshimi i mëparshëm për gjithë soletën ndahet te panelet e saj, që njëri të ndryshojë ose të kthehet më vete
            if (part.Length > 0 && m.Get(Kind, Id) is { Count: > 0 } whole)
            {
                for (int i = 1; i <= parts; i++) if (m.Get(Kind, $"{Id}|{i}").Count == 0) m.Set(Kind, $"{Id}|{i}", new Dictionary<string, string>(whole), Ref);
                m.Set(Kind, Id, new Dictionary<string, string>(), Ref);
            }
        }
        foreach (var k in keys) m.Set(Kind, k, v, Ref);
    }

    /// <summary>Elementet e tipit siç janë në projekt dhe sa copë janë; te travetat paneli i njëjtë në kate të tjera nuk numërohet.</summary>
    (List<string> Ids, int Count)? live0;
    /// <summary>Tipi po të mos kishte ky element vlera të vetat.</summary>
    (List<string> Ids, int Count)? free;
    /// <summary>Elementi u nda nga tipi me vlerat e veta: hapet "vetëm ky element", dhe "i gjithë tipi" i kthen të gjithë bashkë.</summary>
    bool alone; string allLabel = "";
    static bool Typed(string kind) => kind is Footings.Kind or PileDesign.Kind or CapDesign.Kind or PitDesign.Kind or JoistDesign.Kind;
    (List<string> Ids, int Count) LiveType()
    {
        if (live0 is { } was) return was; var c = RebarEditor.Clone(live); List<string>? ids = null; int n = 1;
        if (Kind == PitDesign.Kind) { var pd = PitDesign.Run(c, r).FirstOrDefault(x => x.Ids.Contains(Id)); ids = pd?.Ids; n = pd?.Same ?? 1; }
        else if (Kind == Footings.Kind) { var (pads, strips) = Footings.Run(c, r); var fd = pads.Concat(strips).FirstOrDefault(x => x.Ids.Contains(Id)); ids = fd?.Ids; n = fd?.Same ?? 1; }
        else if (Kind == JoistDesign.Kind) { if (part.Length > 0 && JoistDesign.Run(c, r).SelectMany(f => f.Types).FirstOrDefault(x => x.Panels.Any(q => q.Key == key || q.Twins.Contains(key))) is { } t) { ids = JoistKeys(t); n = t.Panels.Count; } }
        else { var (piles, caps) = PileDesign.Run(c, r); ids = Kind == PileDesign.Kind ? piles.FirstOrDefault(x => x.Ids.Contains(Id))?.Ids : caps.FirstOrDefault(x => x.Ids.Contains(Id))?.Ids; n = ids?.Count ?? 1; }
        live0 = (ids?.ToList() ?? new List<string> { key }, n); return live0.Value;
    }
    static List<string> JoistKeys(JoistType t) => t.Panels.SelectMany(q => q.Twins.Append(q.Key)).ToList();

    /// <summary>Çelësat e të gjithë elementeve të të njëjtit tip (trarët identikë, themelet e grupuara).</summary>
    List<string> GroupKeys()
    {
        if (Kind == BeamDetailer.Kind)
        {
            var lines = Beams.Lines(live);
            var groups = Beams.Group(lines);
            var g = groups.FirstOrDefault(x => x.Lines.Any(l => BeamDetailer.Key(l) == key));
            return g?.Lines.Select(BeamDetailer.Key).ToList() ?? new List<string> { key };
        }
        // themelet, pilotat, kokat, gropat dhe panelet e njëjta: ndryshimi i njërit vlen për të gjithë tipin
        if (Typed(Kind)) return alone && free is { } f ? LiveType().Ids.Concat(f.Ids).Distinct().ToList() : LiveType().Ids.ToList();
        return new List<string> { key };
    }

    // ============================================================ llogaritja

    void Redetail(VkProject p, List<string> log)
    {
        if (Kind == ColumnDetailer.Kind) ColumnDetailer.Run(p, r, log, p.Manual, stackAt);
        else if (Kind == BeamDetailer.Kind) BeamDetailer.Run(p, r, log);
        else if (Kind == WallDetailer.Kind) WallDetailer.Run(p, r, log);
    }

    (EditView View, Dictionary<string, string> Chosen)? Evaluate(IDictionary<string, string> values, bool withoutOwn)
    {
        var p = RebarEditor.Clone(live);
        lastEval = p;
        var log = new List<string>();
        var el = p.Elements.First(e => e.Id == Id);
        var view = new EditView { Ref = Ref, Kind = Kind, Id = Id, NoForces = el is { Cat: Cat.Column or Cat.Beam, Req: null } || el is { Cat: Cat.Wall } wall && !WallStrength.Known(p, wall) };

        if (Kind == ColumnDetailer.Kind)
        {
            var stacks = Columns.Stacks(p, r);
            var s = stacks.FirstOrDefault(x => x.Storeys.Any(t => t.Col.Id == Id));
            if (s is null) return null;
            var st0 = s.Storeys.First(t => t.Col.Id == Id);
            grid = s.Where; level = st0.BaseName; stackAt = s.At;
            int i0 = s.Storeys.IndexOf(st0), lo = i0, hi = i0;
            while (lo > 0 && ColumnDetailer.SameSection(s.Storeys[lo - 1], st0)) lo--;
            while (hi < s.Storeys.Count - 1 && ColumnDetailer.SameSection(s.Storeys[hi + 1], st0)) hi++;
            sameLevels = s.Storeys.Skip(lo).Take(hi - lo + 1).Select(t => t.BaseName).ToList();
            var gr = Columns.Group(stacks).FirstOrDefault(x => x.Members.Contains(s));
            typeAxes = gr?.Members.Select(x => x.Where).ToList() ?? new List<string> { grid };
            typeMark = gr?.Mark ?? s.Mark;
            allLevels = s.Storeys.Select(t => t.BaseName).Distinct().ToList();
            if (s.Storeys.Any(t => t.Col.Rebar.Any(x => x.Origin is not ("auto" or "dore"))))
                view.Notes.Add("Kolona ka armim nga Revit: ndryshimet me dorë nuk zbatohen (ndryshoje në Revit).");
        }
        else if (Kind == BeamDetailer.Kind)
        {
            var ln = Beams.Lines(p).FirstOrDefault(l => l.Spans.Any(sp => sp.El.Id == Id));
            if (ln is null) return null;
            key = BeamDetailer.Key(ln);
        }
        else if (Kind == WallDetailer.Kind)
        {
            var res0 = Walls.Build(p, r, pools: false);
            var s = res0.Stacks.FirstOrDefault(x => x.Storeys.Any(t => t.Els.Any(e => e.Id == Id)));
            if (s is null) return null;
            key = WallDetailer.Key(s);
        }
        else if (Kind == StairDesign.Kind)
        {
            string mk = StairTowers.MarkOf(p, el); key = StairDesign.Key(mk);
            if (storeys is null)
            {
                var all = StairDesign.Storeys(p, r, mk); var c = StairDesign.Run(p, r).FirstOrDefault(x => x.Ids.Contains(Id));
                storeys = c is null ? all : all.Where(s => c.StoreyFlights.Any(f => f.Contains(s.Flights[0]))).ToList(); others = all.Count > storeys.Count;
                // krahu helikoidal ose i kthyer: katet e tipit të tij
                if (c is null) { var curves = StairCurve.Run(p, r).Where(x => x.Mark == mk).ToList(); if (StairCurve.Find(curves, Id) is { } cd) { storeys = StairCurve.Storeys(p, new[] { cd }); others = curves.Sum(x => x.All.Count) + all.Count > storeys.Count; }
                    else { var forms = StairOther.Run(p, r).Where(x => x.Mark == mk).ToList(); if (StairOther.Find(forms, Id) is { } fm) { storeys = StairOther.Storeys(p, new[] { fm }); others = forms.Sum(x => x.All.Count) + all.Count > storeys.Sum(s => s.Flights.Count); } } }
            }
        }
        // soleta e një kati tip: vlerat i mban soleta përfaqësuese e planit (vlejnë për të gjitha katet e njëjta)
        else if (Kind == SlabDesign.Kind) key = bench ? Id : SlabChecks.Find(p, PlanSheet.Floors(p, r), Id)?.Slab.Id ?? Id;
        else if (Kind == JoistDesign.Kind) key = part.Length > 0 ? $"{Id}|{part}" : Id;
        else key = Id;

        withoutOwnPass = withoutOwn; PutCarry(p.Manual);
        if (withoutOwn) Write(p.Manual, new Dictionary<string, string>());
        else { Write(p.Manual, values); PutHand(p.Manual); current = p; }

        Dictionary<string, string> chosen;
        switch (Kind)
        {
            case ColumnDetailer.Kind: chosen = ColumnView(p, view, log); break;
            case BeamDetailer.Kind: chosen = BeamView(p, view, log); break;
            case WallDetailer.Kind: chosen = WallView(p, view, log); break;
            case SlabDesign.Kind when bench: view.Title = SlabTitle(el); chosen = new(p.Manual.Get(Kind, key)); break;
            case SlabDesign.Kind: chosen = SlabView(p, el, view); break;
            case Footings.Kind: chosen = FootingView(p, view); break;
            case StairDesign.Kind: chosen = StairView(p, view); break;
            case RampDesign.Kind: chosen = RampView(p, view); break;
            case PoolDesign.Kind: chosen = PoolView(p, view); break;
            case JoistDesign.Kind: chosen = JoistView(p, view); break;
            case PitDesign.Kind: chosen = PitView(p, view); break;
            case PileDesign.Kind: chosen = PileView(p, view); break;
            case CapDesign.Kind: chosen = CapView(p, view); break;
            default: return null;
        }
        foreach (var l in log.Where(l => l.Contains("nuk kuptohet") || l.Contains("Revit"))) view.Notes.Add(l);
        // hekurat e vizatuar me dorë për këtë element (VKHEKURVIZ)
        foreach (var b in DrawnBars.Of(live.Manual, Kind, Id).OrderBy(b => b.Nr))
        {
            var sh = DrawnBars.Analyze(b.Pts, b.Closed, 1, b.Dia, r);
            view.Drawn.Add($"{DrawnBars.Label(b, sh)}  ({sh.SegText}, kodi {sh.Code}{(b.Sheet.Length > 0 ? ", " + b.Sheet : "")})");
        }
        return (view, chosen);
    }

    static EditField F(string key, string label, string group, FieldKind kind, string hint = "", IEnumerable<int>? dias = null, string name = "")
    {
        var f = new EditField { Key = key, Name = name, Label = label, Group = group, Kind = kind, Hint = hint };
        if (dias is not null) f.Options.AddRange(dias.Select(d => $"Ø{d}"));
        return f;
    }

    /// <summary>"Zbato te": e para është zgjedhja kur nuk preket gjë.</summary>
    void Scopes(EditField f, string all) => f.Options.AddRange(typeFirst ? new[] { all, GroupOne } : new[] { GroupOne, all });
    /// <summary>"Zbato te" kur ka disa elemente të njëjta: gjithë tipi ose vetëm ky.</summary>
    void TypeScope(EditView view, string mark, IEnumerable<string> ids, int count, string unit = "copë")
    {
        // emri i tipit mbetet ai i hapjes: marka ndryshon sapo elementi merr vlera të vetat
        if (withoutOwnPass) free = (ids.ToList(), count); int n = withoutOwnPass || alone ? free?.Count ?? 1 : LiveType().Count; if (n <= 1) return;
        if (allLabel.Length == 0) allLabel = $"{GroupAll} {mark} ({n} {unit})";
        var f = F(Scope, "Zbato te", "Shtrirja", FieldKind.Choice); Scopes(f, allLabel); view.Fields.Add(f);
    }
    /// <summary>As që duhet dhe As që ka për një fushë.</summary>
    static void Need(EditView view, string field, string text, double need, double have, string unit = "mm²/m", string where = "") => view.Fields.FirstOrDefault(f => f.Key == field)?.As.Add(new EditNeed(where, text, need, have, unit));
    static string OS(double d, double s) => $"Ø{d:0}/{Num.Cm5(s)}";

    static void AddChecks(EditView view, IEnumerable<ElementCheck> checks)
    {
        foreach (var c in checks)
            foreach (var l in c.Lines) view.Checks.Add(l);
    }

    // ------------------------------------------------------------ kolona

    Dictionary<string, string> ColumnView(VkProject p, EditView view, List<string> log)
    {
        ColumnDetailer.Run(p, r, log, p.Manual, stackAt);
        var stacks = Columns.Stacks(p, r);
        var groups = Columns.Group(stacks);
        var s = stacks.First(x => x.Storeys.Any(t => t.Col.Id == Id));
        var st = s.Storeys.First(t => t.Col.Id == Id);
        view.Title = $"KOLONA {s.Mark} — {st.BaseName}";
        view.Where = "aksi " + grid;
        view.Section = st.Sec.Label;
        var dias = r.ColumnDia.Concat(r.ColumnDiaExtra).Distinct().OrderBy(x => x);
        if (st.Sec.IsRect && st.Col.Profile is null)
            view.Fields.Add(F("seksioni", "Seksioni b × h (cm)", "Seksioni", FieldKind.Bars, "p.sh. 50x60 – forcat e MIDAS-it mbeten nga modeli"));
        view.Fields.Add(F("gjatësor", "Hekuri gjatësor", "Gjatësor", FieldKind.Bars, st.Sec.IsRect ? "p.sh. 4x3Ø20 (shufra në b × në h) ose 12Ø20" : "p.sh. 12Ø20", dias));
        view.Fields.Add(F("stafat", "Stafat Ø / kritike / mesi (cm)", "Stafat", FieldKind.Stirrups, "p.sh. Ø8/10/15", new[] { 8, 10, 12 }));
        view.Fields.Add(F("hapi mbivendosje", "Hapi te mbivendosja mbi soletë (cm)", "Stafat", FieldKind.Spacing, "p.sh. 10"));
        view.Fields.Add(F("hapi lart", "Hapi kritik lart + nyja (cm)", "Stafat", FieldKind.Spacing, "p.sh. 12.5"));
        if (st.Sec.IsRect)
        {
            var fo = F("forma", "Forma e stafave", "Stafat", FieldKind.Choice);
            fo.Options.AddRange(ManualSpec.TieForms);
            view.Fields.Add(fo);
            // këmbët: 2 … numri i shufrave në atë drejtim
            var grid0 = ManualSpec.ParseLong(p.Chosen.GetValueOrDefault(Kind + ":" + Id)?.GetValueOrDefault("gjatësor") ?? "", st.Sec.B, st.Sec.H);
            if (grid0 is not null)
            {
                var kb = F("këmbë b", "Këmbët e stafave sipas b", "Stafat", FieldKind.Choice);
                kb.Options.AddRange(Enumerable.Range(2, Math.Max(1, grid0.Nx - 1)).Select(x => x.ToString()));
                view.Fields.Add(kb);
                var kh = F("këmbë h", "Këmbët e stafave sipas h", "Stafat", FieldKind.Choice);
                kh.Options.AddRange(Enumerable.Range(2, Math.Max(1, grid0.Ny - 1)).Select(x => x.ToString()));
                view.Fields.Add(kh);
            }
        }
        var lp = F("mbivendosja", "Mbivendosja mbi soletë (l0)", "Mbivendosja", FieldKind.Choice);
        lp.Options.AddRange(new[] { 40, 45, 50, 56, 60, 65, 70 }.Select(x => $"{x}Ø"));
        view.Fields.Add(lp);
        var ft = F("te themeli", "Te themeli", "Mbivendosja", FieldKind.Choice);
        ft.Options.AddRange(ManualSpec.FootModes);
        view.Fields.Add(ft);
        var tp = F("te maja", "Te maja", "Mbivendosja", FieldKind.Choice);
        tp.Options.AddRange(ManualSpec.TopModes);
        view.Fields.Add(tp);
        var sc = F(Scope, "Zbato te", "Shtrirja", FieldKind.Choice);
        sc.Options.AddRange(sameLevels.Count > 1 ? new[] { ColOne, ColSame, ColAll } : new[] { ColOne, ColAll });
        view.Fields.Add(sc);
        if (typeAxes.Count > 1)
        {
            var ty = F(TypeKey, "Vlen për", "Shtrirja", FieldKind.Choice);
            ty.Options.AddRange(new[] { TypeOne, TypeAllLabel });
            view.Fields.Add(ty);
        }
        var chk = Checker.Run(p, r, Cat.Column, new HashSet<string> { Id });
        AddChecks(view, chk);
        // prerja e katit (si te fleta K-K)
        var g = groups.FirstOrDefault(x => x.Members.Contains(s));
        if (g is not null)
        {
            int idx = s.Storeys.IndexOf(st);
            var rep = g.Rep.Storeys.Count > idx ? g.Rep.Storeys[idx] : g.Rep.Storeys[0];
            var cut = ColumnSheet.Cuts(g.Rep, r).FirstOrDefault(c => c.Storeys.Contains(rep));
            if (cut is not null)
            {
                view.Preview = ColumnSheet.SectionRow(g, cut, r, 20, 200, p.Info.CoverColumn).D;
                view.PreviewScale = 20;
            }
        }
        // paneli i dritares: forma, mbivendosja, këmba dhe maja (vlerat e pluginit kur nuk janë me dorë)
        var spec = ToSpec(Values.Where(x => !Meta(x.Key)).ToDictionary(x => x.Key, x => x.Value), level);
        var pd = ColumnPanel.Build(p, r, Id, withoutOwnPass ? null : spec, chk);
        view.Column = pd; if (pd is not null && typeMark.Length > 0) pd.Mark = typeMark;      // shenja nuk ndryshon para ruajtjes
        return StoreyValues(p, r, Id, pd);
    }
    /// <summary>Kolonat: vlerat e katit siç janë te modeli i armuar – shufrat, stafat sipas zonave dhe zgjedhjet e panelit <paramref name="pd"/>.</summary>
    internal static Dictionary<string, string> StoreyValues(VkProject p, Urim r, string Id, ColumnPanelData? pd)
    {
        var ch = new Dictionary<string, string>(p.Chosen.GetValueOrDefault(ColumnDetailer.Kind + ":" + Id) ?? new());
        // stafat nga zonat e vendosura (kati i lexuar sërish, me armimin e ri)
        var st1 = Columns.Stacks(p, r).SelectMany(x => x.Storeys).FirstOrDefault(t => t.Col.Id == Id);
        if (st1 is not null && Columns.StirrupZones(st1) is { Count: > 0 } zs)
        {
            var named = st1.Stirrups.Where(x => x.Zone is not null).ToList();
            double Sp(params string[] zn) => named.Where(x => zn.Contains(x.Zone)).Select(x => x.Spacing).DefaultIfEmpty(0).Min();
            double sc0 = Sp("kritike poshtë", "kritike"), sm = Sp("mesi");
            if (sc0 <= 0) sc0 = zs.Min(z => z.S);
            if (sm <= 0) sm = zs.Max(z => z.S);
            ch["stafat"] = $"Ø{zs.Max(z => z.Dia):0}/{Num.F(sc0 / 10, "0.#")}/{Num.F(sm / 10, "0.#")}";
            if (Sp("mbivendosja") is > 0 and var sl) ch["hapi mbivendosje"] = Num.F(sl / 10, "0.#");
            if (Sp("kritike lart", "nyja") is > 0 and var su) ch["hapi lart"] = Num.F(su / 10, "0.#");
        }
        if (pd is not null)
        {
            if (pd.Ties.FirstOrDefault(t => t.Auto) is { } ta) ch["forma"] = ta.Key;
            if (pd.HasLap && pd.LapAuto > 0) ch["mbivendosja"] = $"{pd.LapAuto}Ø";
            ch["te themeli"] = r.ColumnFoot;
            ch["te maja"] = r.ColumnTop;
            if (pd.CanResize) ch["seksioni"] = $"{Num.Cm(st1?.Sec.B ?? pd.SrcB)}x{Num.Cm(st1?.Sec.H ?? pd.SrcH)}";
            if (pd.LegsB > 0) ch["këmbë b"] = pd.LegsB.ToString();
            if (pd.LegsH > 0) ch["këmbë h"] = pd.LegsH.ToString();
        }
        return ch;
    }

    // ------------------------------------------------------------ trau

    Dictionary<string, string> BeamView(VkProject p, EditView view, List<string> log)
    {
        BeamDetailer.Run(p, r, log);
        var lines = Beams.Lines(p);
        Beams.Group(lines);
        var ln = lines.First(l => l.Spans.Any(sp => sp.El.Id == Id));
        var span = ln.Spans.First(sp => sp.El.Id == Id);
        view.Title = $"TRAU {span.Label(ln.Mark.Length > 0 ? ln.Mark : "T")} — {ln.Level}";
        view.Where = ln.Axis.Length > 0 ? "aksi " + ln.Axis : "";
        view.Section = $"{Num.Cm(span.B)}x{Num.Cm(span.H)}";
        var dias = r.BeamDia.Concat(new[] { 12, 14, 22, 25 }).Distinct().OrderBy(x => x).ToArray();
        view.Fields.Add(F("sipër", "Sipër, të vazhdueshëm", "Sipër", FieldKind.Bars, "p.sh. 2Ø16", dias));
        view.Fields.Add(F("shtesë Ø", "Shtesat sipër Ø", "Sipër", FieldKind.Dia, "", dias));
        for (int k = 0; k < ln.Spans.Count + 1; k++)
        {
            var sup = k < ln.Spans.Count ? ln.Spans[k].Left : ln.Spans[^1].Right;
            string at = sup is null ? (k == 0 ? "skaji i lirë majtas" : "skaji i lirë djathtas")
                      : sup.Grid.Length > 0 ? $"aksi {sup.Grid}" : $"mbështetja {k + 1}";
            view.Fields.Add(F($"shtesë {k}", $"Shtesa sipër, {at}", "Sipër", FieldKind.Count, "numri i shtesave (0 = pa shtesa)"));
        }
        view.Fields.Add(F("poshtë Ø", "Poshtë Ø", "Poshtë", FieldKind.Dia, "", dias));
        for (int i = 0; i < ln.Spans.Count; i++)
            view.Fields.Add(F($"poshtë {i}", $"Poshtë, hapësira {ln.Spans[i].Label(ln.Mark.Length > 0 ? ln.Mark : "T")}", "Poshtë", FieldKind.Count, "numri i shufrave (≥ 2)"));
        // trau i themelit armohet i kthyer përmbys: "shtesat" janë poshtë te kolonat, shufrat e hapësirës sipër
        if (Beams.Flips(ln)) foreach (var f in view.Fields) { f.Label = Beams.FlipWords(f.Label); f.Group = Beams.FlipWords(f.Group); }
        view.Fields.Add(F("stafat", "Stafat Ø / kritike / mesi (cm)", "Stafat", FieldKind.Stirrups, "p.sh. Ø8/10/20", new[] { 8, 10, 12 }));
        var sc = F(Scope, "Zbato te", "Shtrirja", FieldKind.Choice);
        Scopes(sc, GroupAll + (ln.Mark.Length > 0 ? " " + ln.Mark : ""));
        view.Fields.Add(sc);
        // hapësira e klikuar: të gjitha kontrollet; hapësirat e tjera të linjës (ndryshimet i prekin edhe ato): vetëm ato që nuk kalojnë
        foreach (var ec in Checker.Run(p, r, Cat.Beam, ln.Spans.Select(x => x.El.Id).ToHashSet()).OrderBy(c => c.Ids.Contains(Id) ? 0 : 1))
            foreach (var l in ec.Lines)
                if (ec.Ids.Contains(Id)) view.Checks.Add(l);
                else if (!l.Ok) view.Checks.Add(l with { Name = $"{ec.Mark}: {l.Name}" });
        // prerjet te mbështetja dhe në mes të hapësirës së klikuar
        double off = Math.Min(0.15 * span.Ln, 600);
        var cuts = new List<BeamSheet.CutAt>();
        if (!span.Cantilever || span.Left is not null) cuts.Add(new BeamSheet.CutAt(span.Face0 + off, span, 1));
        cuts.Add(new BeamSheet.CutAt(span.Mid, span, 2));
        var d = new Drawing("prerjet");
        double x = 0;
        foreach (var c in cuts)
        {
            var sd = BeamSheet.Section(ln, c, new List<BeamSheet.CutAt> { c }, r, c.No);
            var bb = sd.Extents;
            d.Add(sd, new P2(x - bb.MinX, -bb.MaxY));
            d.Add(new Text(new P2(x + (bb.W) / 2, -bb.H - 6), 2.5, c.No == 1 ? "te mbështetja" : "në mes", Layers.Text, HA.Center, VA.Top));
            x += bb.W + 12;
        }
        view.Preview = d;
        view.PreviewScale = BeamSheet.SecScale;
        return p.Chosen.GetValueOrDefault(Kind + ":" + key) ?? new();
    }

    // ------------------------------------------------------------ muri

    Dictionary<string, string> WallView(VkProject p, EditView view, List<string> log)
    {
        var res = WallDetailer.Run(p, r, log);
        var s = res.Stacks.First(x => x.Storeys.Any(t => t.Els.Any(e => e.Id == Id)));
        var st = s.Storeys.First(t => t.Els.Any(e => e.Id == Id));
        var pl = WallDetailer.Plan(p, res, s, r);
        view.Title = $"MURI {(s.Mark.Length > 0 ? s.Mark : "M")} — {st.BaseName}";
        view.Where = Walls.AxisOf(p, s) is { } ax ? "aksi " + ax : "";
        view.Section = $"t={Num.Cm(st.T)} L={Num.F((st.U1 - st.U0) / 1000, "0.00")} m";
        var body = new[] { 10, 12, 14, 16 };
        view.Fields.Add(F("vertikale", "Vertikalet e trupit Ø / hapi (cm)", "Trupi", FieldKind.Mesh, "p.sh. Ø12/20", body));
        view.Fields.Add(F("horizontale", "Horizontalet Ø / hapi (cm)", "Trupi", FieldKind.Mesh, "p.sh. Ø10/20", body));
        if (pl.Seismic || pl.Levels.Any(x => x.Zones.Count > 0))
        {
            view.Fields.Add(F("skajet Ø", "Elementet skajore Ø", "Skajet", FieldKind.Dia, "", r.WallEndDia.Concat(new[] { 14, 22 }).Distinct().OrderBy(x => x)));
            view.Fields.Add(F("stafat", "Stafat e skajeve Ø / kritike / mesi (cm)", "Skajet", FieldKind.Stirrups, "p.sh. Ø8/10/15", new[] { 8, 10 }));
            if (pl.Seismic) view.Fields.Add(F("NEd", "NEd te baza e murit, G + ψ2·Q (kN)", "Skajet", FieldKind.Spacing, "bosh = vlerësim nga sipërfaqja"));
        }
        // kati i klikuar: të gjitha kontrollet; katet e tjera (ndryshimi zbatohet për gjithë murin): vetëm ato që nuk kalojnë
        foreach (var ec in Checker.Run(p, r, Cat.Wall, s.Storeys.SelectMany(t => t.Els).Select(e => e.Id).ToHashSet()))
            foreach (var l in ec.Lines)
                if (ec.Ids.Contains(Id)) view.Checks.Add(l);
                else if (!l.Ok) view.Checks.Add(l with { Name = $"{ec.Level}: {l.Name}" });
        int k = s.Storeys.IndexOf(st);
        var L = pl.Levels.FirstOrDefault(x => x.K == k) ?? pl.Levels.FirstOrDefault();
        if (L is not null) { view.Preview = WallSketch(pl, L, 25); view.PreviewScale = 25; }
        return p.Chosen.GetValueOrDefault(Kind + ":" + key) ?? new();
    }

    /// <summary>
    /// Prerja në plan e murit në një kat: betoni, vertikalet dhe horizontalet te vendi i tyre (muri sizmik: horizontalet jashtë;
    /// muri i bazamentit: vertikalet jashtë), stafat e skajeve. Muri i gjatë tregohet me të dy skajet dhe mesin e ndërprerë.
    /// </summary>
    static Drawing WallSketch(WallPlan pl, WallLevel L, int sc)
    {
        double k = 1.0 / sc, t = L.St.T;
        var d = new Drawing("prerja e murit");
        double u0 = L.Ue0, u1 = L.Ue1;
        // mesi i ndërprerë: nga ca deri te cb (të dyja në mes të hapit të vertikaleve), hapësira në letër 5 mm
        const double keep = 1500;
        double ca = u1, cb = u1;
        if (u1 - u0 > 2 * keep + 600 && !L.Doors.Any(o => o.U1 > u0 + keep && o.U0 < u1 - keep) && !L.Zones.Any(z => z.Max > u0 + keep && z.Min < u1 - keep))
        {
            var us = L.Us.Select(x => x.U).OrderBy(x => x).ToList();
            double Mid(double u) { int n = us.FindIndex(x => x > u); return n > 0 ? (us[n - 1] + us[n]) / 2 : u; }
            ca = Mid(u0 + keep); cb = Mid(u1 - keep);
        }
        bool cut = cb > ca + 1;
        double skip = cut ? cb - ca - 5 / k : 0;
        P2 M(double u, double v) => new((u - u0 - (cut && u >= cb - 1 ? skip : 0)) * k, v * k);
        // muri tjetër te qoshja ose te T-ja: betoni është një (pa vijë ndarëse), krahu i tij ndërpritet pas 25 cm
        const double stub = 250;
        bool Side(WallEnd e, int f) => e.Other is not null && (e.Kind == EndKind.Tee || Math.Sign(e.OtherDir.Dot(pl.S.N)) == f);
        static double Outer(WallEnd e) => e.Kind is EndKind.CornerOther or EndKind.Tee or EndKind.Column ? e.Far : e.Face;
        double FaceAt(WallEnd e, int f) => e.Other is null ? e.Face
            : e.Kind == EndKind.CornerOwn ? (Side(e, f) ? e.Face + e.In * e.OtherT : e.Face)
            : Side(e, f) ? e.Face : e.Far;
        double uo0 = Outer(L.E0), uo1 = Outer(L.E1);
        // kolonat që muri takon: një beton me murin, pjesa e tyre deri 25 cm nga faqja e murit
        double cLo = 0, cUp = 0; bool Capped(WallEnd e) => e.Kind == EndKind.Column;
        foreach (var c in L.St.Columns)
        {
            if (cut && c.U0 < cb && c.U1 > ca) continue;      // pjesa e ndërprerë e murit
            double v0 = Math.Max(c.V0 - L.St.Off, -t / 2 - stub), v1 = Math.Min(c.V1 - L.St.Off, t / 2 + stub); cLo = Math.Min(cLo, v0 + t / 2); cUp = Math.Max(cUp, v1 - t / 2);
            var q = new List<P2> { M(c.U0, v0), M(c.U1, v0), M(c.U1, v1), M(c.U0, v1) };
            d.Add(new Hatch(q, Layers.ConcreteFill)); d.Add(new PLine(q, true, Layers.Concrete));
            d.Add(new Text((q[0] + q[2]) * 0.5, 2.0, c.Label, Layers.Text, HA.Center, VA.Middle, c.V1 - c.V0 > c.U1 - c.U0 ? Math.PI / 2 : 0));
        }
        var parts = cut ? new[] { (A: uo0, B: ca), (A: cb, B: uo1) } : new[] { (A: uo0, B: uo1) };
        foreach (var (a, b) in parts)
        {
            d.Add(new Hatch(new List<P2> { M(a, -t / 2), M(b, -t / 2), M(b, t / 2), M(a, t / 2) }, Layers.ConcreteFill));
            foreach (var f in new[] { +1, -1 })
                d.Add(new Line(M(a <= uo0 + 1 ? FaceAt(L.E0, f) : a, f * t / 2), M(b >= uo1 - 1 ? FaceAt(L.E1, f) : b, f * t / 2), Layers.Concrete));
            if (a <= uo0 + 1 && Capped(L.E0)) { } else if (a <= uo0 + 1) d.Add(new Line(M(a, -t / 2), M(a, t / 2), Layers.Concrete)); else ColumnSheet.Break(d, M(a, -t / 2), M(a, t / 2));
            if (b >= uo1 - 1 && Capped(L.E1)) { } else if (b >= uo1 - 1) d.Add(new Line(M(b, -t / 2), M(b, t / 2), Layers.Concrete)); else ColumnSheet.Break(d, M(b, -t / 2), M(b, t / 2));
        }
        foreach (var e in new[] { L.E0, L.E1 })
            foreach (var f in new[] { +1, -1 })
            {
                if (!Side(e, f)) continue;
                double xa = e.Face, xb = e.Kind == EndKind.CornerOwn ? e.Face + e.In * e.OtherT : e.Far, v0 = f * t / 2, v1 = f * (t / 2 + stub);
                d.Add(new Hatch(new List<P2> { M(xa, v0), M(xb, v0), M(xb, v1), M(xa, v1) }, Layers.ConcreteFill));
                d.Add(new Line(M(xa, v0), M(xa, v1), Layers.Concrete)); d.Add(new Line(M(xb, v0), M(xb, v1), Layers.Concrete));
                ColumnSheet.Break(d, M(xa, v1), M(xb, v1));
            }
        double lo = Math.Min(-t / 2 + cLo, -t / 2 - (Side(L.E0, -1) || Side(L.E1, -1) ? stub : 0)), up = Math.Max(t / 2 + cUp, t / 2 + (Side(L.E0, +1) || Side(L.E1, +1) ? stub : 0));
        foreach (var o in L.Doors)
        {
            var gap = new List<P2> { M(o.U0, -t / 2), M(o.U1, -t / 2), M(o.U1, t / 2), M(o.U0, t / 2) };
            d.Add(new Hatch(gap, Layers.PlanMask));
            d.Add(new Line(M(o.U0, -t / 2), M(o.U1, t / 2), Layers.Thin));
        }
        double ci = pl.CoverIn > 0 ? pl.CoverIn : 30, off = L.St.Off;
        // horizontalet: jashtë vertikaleve te muri sizmik, brenda tyre te muri i bazamentit
        foreach (var (a, b, ea, eb) in L.Piers.Count > 0 ? L.Piers : new List<(double, double, WallEnd, WallEnd)> { (u0, u1, L.E0, L.E1) })
        {
            // te kolona në mes të murit horizontalet vazhdojnë nëpër të
            double a1 = a > u0 + 1 && Capped(ea) ? ea.Far : (a <= u0 + 1 ? uo0 : a) + ci, b1 = b < u1 - 1 && Capped(eb) ? eb.Face : (b >= u1 - 1 ? uo1 : b) - ci;
            foreach (var (x0, x1) in cut ? new[] { (a1, ca), (cb, b1) } : new[] { (a1, b1) })
                foreach (var f in new[] { +1, -1 })
                    d.Add(new Line(M(x0, pl.VHor(L.St, f) - off), M(x1, pl.VHor(L.St, f) - off), Layers.Bar));
        }
        // stafat e skajeve
        foreach (var z in L.Zones)
        {
            double hv = t / 2 - ci - pl.DstOf(L) / 2.0;
            var hoop = new List<P2> { M(z.Min, -hv), M(z.Max, -hv), M(z.Max, hv), M(z.Min, hv) };
            if (z.Bend is { } bd)
            {
                // stafa e përbashkët me murin tjetër: pjesa e këtij krahu deri te kthesa
                var q = bd.Ring.Select(pl.S.Local).ToList(); var arm = bd.Owner(pl) ? new[] { q[1], q[0], q[5], q[4] } : new[] { q[1], q[2], q[3], q[4] };
                d.Add(new PLine(arm.Select(x => M(x.X, x.Y - off)).ToList(), false, Layers.Stirrup)); continue;
            }
            d.Add(new PLine(hoop, true, Layers.Stirrup));
        }
        // vertikalet
        foreach (var (u, z) in L.Us.Where(x => !cut || x.U <= ca || x.U >= cb))
            foreach (var f in new[] { +1, -1 })
                d.Add(new Circle(M(z?.At(u, f) ?? u, pl.VVert(L.St, f, z is not null) - off), Math.Max(0.45, (z is not null ? pl.EndDia(L.St) : pl.BodyDia(L.St, f)) / 2.0 * k), Layers.BarDot, true));
        double w = M(u1, 0).X;
        d.Add(new Dim(M(u0, lo), M(u1, lo), -6, sc, Layers.Dim, cut ? Num.Cm(u1 - u0) : null));
        d.Add(new Dim(M(uo1, -t / 2), M(uo1, t / 2), -6, sc, Layers.Dim));
        double ty = up * k + 4, tb = lo * k - 10;
        if (pl.Earth != 0)
        {
            // muri i bazamentit: faqja nga dheu dhe faqja e brendshme mund të kenë armim të ndryshëm
            d.Add(new Text(new P2(w / 2, pl.Earth > 0 ? ty : tb), 2.5, $"nga dheu: vertikale {pl.VText(L.St, pl.Earth)}", Layers.Text, HA.Center, pl.Earth > 0 ? VA.Bottom : VA.Top));
            d.Add(new Text(new P2(w / 2, pl.Earth > 0 ? tb : ty), 2.5, $"brenda: vertikale {pl.VText(L.St, -pl.Earth)}", Layers.Text, HA.Center, pl.Earth > 0 ? VA.Top : VA.Bottom));
            d.Add(new Text(new P2(w / 2, ty + 5), 2.5, $"horizontale {pl.HTextOf(L.St)} në të dy faqet", Layers.Text, HA.Center, VA.Bottom));
            return d;
        }
        d.Add(new Text(new P2(0, ty), 2.5, $"vertikale Ø{pl.BodyDia(L.St, -pl.Earth)}/{Num.F(pl.VStep(L.St) / 10, "0.#")}, horizontale Ø{pl.HorDia(L.St)}/{Num.F(pl.HStep(L.St) / 10, "0.#")}", Layers.Text));
        if (L.Zones.Count > 0)
            d.Add(new Text(new P2(0, ty + 4), 2.5, $"skajet {L.Zones.Sum(z => z.Bars.Count) * 2}Ø{pl.EndDia(L.St)}, stafa Ø{pl.DstOf(L)}/{Num.F(pl.HoopCrit(L.St) / 10, "0.#")}–{Num.F(pl.HoopNorm(L.St) / 10, "0.#")}", Layers.Text));
        return d;
    }

    // ------------------------------------------------------------ soleta

    static string SlabTitle(Element el) => $"SOLETA {(el.Mark.Length > 0 ? el.Mark : el.Type)}";
    Dictionary<string, string> SlabView(VkProject p, Element el, EditView view)
    {
        PileDesign.Normalize(p);
        var fl = SlabChecks.Find(p, PlanSheet.Floors(p, r), key)?.Floor;
        view.Title = SlabTitle(el);
        view.Section = $"h={Num.Cm(el.B > 0 ? el.B : r.DefaultSlab)}";
        var dias = r.SlabDia.Concat(r.RaftDia).Distinct().OrderBy(x => x).ToArray();
        foreach (var lay in new[] { "poshtë", "sipër" })
            foreach (var ax in new[] { "X", "Y" })
                view.Fields.Add(F($"{lay} {ax}", $"Rrjeta e {(lay == "poshtë" ? "poshtme" : "sipërme")} {ax}: Ø / hapi (cm)", lay == "poshtë" ? "Rrjeta e poshtme" : "Rrjeta e sipërme",
                                  FieldKind.Mesh, "p.sh. Ø10/20", dias));
        if (fl is null) { view.Notes.Add("Soleta nuk gjendet në asnjë plan (kuota?)."); return new(); }
        view.Where = PlanSheet.ViewTitle(fl).Replace("PLANI I STRUKTURAVE ", "").Replace("PLANI I THEMELEVE ", "");
        var fd = SlabDesign.Floor(p, fl, r);
        var pans = fd.Panels.Where(x => x.P.S.Id == key).ToList();
        double h = pans.Count > 0 ? pans[0].H : el.B;
        view.Checks.AddRange(SlabChecks.Lines(fd, key, h));
        string tag = el.Mark.Length > 0 ? el.Mark : el.Type;
        foreach (var w in fd.Warnings.Where(w => tag.Length > 0 && w.Contains(tag))) view.Notes.Add(w);
        var ch = p.Chosen.GetValueOrDefault(Kind + ":" + key) ?? new();
        view.Preview = MeshSketch(h, el.Cat == Cat.Foundation ? p.Info.CoverFoundation : p.Info.CoverSlab, ch, 20);
        view.PreviewScale = 20;
        return ch;
    }

    /// <summary>Prerja e një rripi 1 m të soletës: shufrat X si vija, shufrat Y si pika, në të dy shtresat.</summary>
    static Drawing MeshSketch(double h, double cover, IReadOnlyDictionary<string, string> ch, int sc)
    {
        double k = 1.0 / sc, W = 1000;
        var d = new Drawing("rripi 1 m");
        var rc = new List<P2> { new(0, 0), new(W * k, 0), new(W * k, h * k), new(0, h * k) };
        d.Add(new Hatch(rc, Layers.ConcreteFill));
        d.Add(new PLine(rc, true, Layers.Concrete));
        void Layer(string lay, bool top)
        {
            var x = ManualValues.Mesh(ch, lay + " X"); var y = ManualValues.Mesh(ch, lay + " Y");
            if (x is null && y is null) return;
            double dx = x?.D ?? 10, dy = y?.D ?? 10;
            double zx = top ? h - cover - dx / 2 : cover + dx / 2;
            double zy = top ? zx - dx / 2 - dy / 2 : zx + dx / 2 + dy / 2;
            if (x is not null) d.Add(new PLine(new List<P2> { new(cover * k, zx * k), new((W - cover) * k, zx * k) }, false, Layers.Bar, Math.Max(0.35, dx * k)));
            if (y is { } yy)
                for (double u = yy.S / 2; u < W; u += yy.S)
                    d.Add(new Circle(new P2(u * k, zy * k), Math.Max(0.45, dy / 2 * k), Layers.BarDot, true));
            string txt = $"{lay}: X {(x is { } a ? $"Ø{a.D}/{Num.F(a.S / 10, "0.#")}" : "—")}   Y {(y is { } b ? $"Ø{b.D}/{Num.F(b.S / 10, "0.#")}" : "—")}";
            d.Add(new Text(new P2(0, top ? h * k + 3 : -3), 2.5, txt, Layers.Text, HA.Left, top ? VA.Bottom : VA.Top));
        }
        Layer("poshtë", false);
        Layer("sipër", true);
        d.Add(new Dim(new P2(W * k, 0), new P2(W * k, h * k), -5, sc, Layers.Dim));
        return d;
    }

    // ------------------------------------------------------------ themeli

    /// <summary>Shkalla: kryesoret poshtë, hekuri sipër te gjunjët dhe shpërndarëset për të gjithë krahët e markës.</summary>
    Dictionary<string, string> StairView(VkProject p, EditView view)
    {
        var cases = StairDesign.Run(p, r);
        string at = OnlyAt(p == current ? Values : new Dictionary<string, string>())?.Flights[0] ?? Id;
        var sc = cases.FirstOrDefault(x => x.Ids.Contains(at)) ?? cases.FirstOrDefault(x => x.Ids.Contains(Id));
        if (sc is null) { var curves = StairCurve.Run(p, r); if ((StairCurve.Find(curves, at) ?? StairCurve.Find(curves, Id)) is { } cd) return CurveView(p, view, cd); var forms = StairOther.Run(p, r); if ((StairOther.Find(forms, at) ?? StairOther.Find(forms, Id)) is { } fm) return FormView(p, view, fm); }
        sc ??= cases.FirstOrDefault(x => StairDesign.Key(x.Mark) == key);
        if (sc is null || sc.Flights.Count == 0) { view.Notes.Add(StairDesign.Undesigned(p, r).Where(x => x.Flights.Any(e => e.Id == Id)).Select(x => $"Shkalla {x.Mark} nuk projektohet: {x.Why}").FirstOrDefault() ?? "Elementi nuk është krah ose pushim shkalle me ngritje."); view.Title = "SHKALLA"; return new(); }
        var f0 = sc.Flights[0];
        view.Title = $"SHKALLA {sc.Mark}";
        view.Section = $"t={Num.Cm(f0.F.T)} B={Num.Cm(f0.F.B)} {f0.F.N}×{Num.Step(f0.F.R)}/{Num.Step(f0.F.G)}";
        StoreyField(view, sc.Mark);
        view.Where = (sc.Floors.Count > 1 ? $"{sc.Levels[0]} ÷ {sc.Levels[^1]} ({sc.Floors.Count} kate të njëjta)" : $"{sc.Level} → {sc.LevelTo}") + (sc.Same > sc.Floors.Count ? $", ×{sc.Same}" : "");
        var dias = new[] { 8, 10, 12, 14, 16 };
        view.Fields.Add(F("kryesoret", "Kryesoret poshtë: Ø / hapi (cm)", "Krahu dhe pushimi", FieldKind.Mesh, "p.sh. Ø12/15", dias));
        view.Fields.Add(F("sipër", "Sipër te gjunjët: Ø / hapi (cm)", "Krahu dhe pushimi", FieldKind.Mesh, "p.sh. Ø10/15", dias));
        view.Fields.Add(F("shpërndarëse", "Shpërndarëse poshtë: Ø / hapi (cm)", "Tërthore", FieldKind.Mesh, "p.sh. Ø8/20 (sipër Ø8/25)", dias));
        view.Fields.Add(F(StairDesign.KeyReachLo, "Sipër te gjuri poshtë: gjatësia në krah (cm)", "Gjatësia e hekurit sipër", FieldKind.Spacing, "në plan nga ngritja e parë; zakonisht 0.25·l"));
        view.Fields.Add(F(StairDesign.KeyReachHi, "Sipër te gjuri lart: gjatësia në krah (cm)", "Gjatësia e hekurit sipër", FieldKind.Spacing, "në plan nga ngritja e fundit; zakonisht 0.25·l"));
        AddChecks(view, Checker.Run(p, r, Cat.Stair, new HashSet<string>(sc.Ids)));
        foreach (var w in sc.Warnings.Concat(sc.Flights.SelectMany(x => x.Warnings)).Distinct()) view.Notes.Add(w);
        var d = new Drawing("shkalla");
        double y = 0;
        var cuts = sc.Flights.Select(fd => (Fd: fd, D: StairSheet.Section(sc, fd, 25))).ToList();
        foreach (var (fd, se) in cuts)
        {
            var b = se.Extents;
            d.Add(se, new P2(-b.MinX, y - b.MaxY));
            y -= b.H + 12;
        }
        view.Preview = d;
        view.PreviewScale = 25;
        view.Kg = sc.Weight / Math.Max(1, sc.Same);
        void As(string field, Func<FlightDesign, (double D, double S, double Need, double Have)> of) => view.Fields.First(x => x.Key == field).As.AddRange(sc.Flights.Select(x => (x.Cut, V: of(x))).Select(x => new EditNeed(sc.Flights.Count > 1 ? $"krahu {x.Cut}" : "", $"Ø{x.V.D:0}/{Num.Cm5(x.V.S)}", x.V.Need, x.V.Have)));
        As("kryesoret", x => (x.DiaB, x.SB, x.AsReq, x.AsProvB)); As("sipër", x => (x.DiaT, x.ST, x.AsTopReq, x.AsProvT)); As("shpërndarëse", x => (x.DiaD, x.SD, 0.2 * x.AsProvB, Urim.Area(x.DiaD) * 1000 / x.SD));
        // te skeda "Armimi" krahët janë bashkë, me gjatësitë që tërhiqen; shkallë më e vogël = shkrimet dalin më të mëdha kundrejt betonit
        const int Sc = 30; view.Wide = Shelf(cuts.Select(c => ("", StairSheet.Section(sc, c.Fd, Sc))).ToList(), (i, off) =>
        {
            var fd = cuts[i].Fd; var up = new P2(fd.F.G, fd.F.R).Unit; double per = Sc / 10.0 * up.X, max = fd.F.Lh / 10;
            void Grip(string field, string name, string bar, P2 dir, double now) { if (fd.Bars.FirstOrDefault(b => b.Name.StartsWith(bar)) is { Path.Count: > 0 } x) view.Handles.Add(new EditHandle(field, name, x.Path[0] * (1.0 / Sc) + off, dir, now / 10, per, Math.Min(20, max), max)); }
            Grip(StairDesign.KeyReachLo, "Sipër te gjuri poshtë", "sipër te gjuri i poshtëm", up, fd.ReachLo); Grip(StairDesign.KeyReachHi, "Sipër te gjuri lart", "sipër te gjuri i sipërm", up * -1, fd.ReachHi);
        });
        return StairDesign.Chosen(f0);
    }

    /// <summary>Fusha "Vlen për": të gjitha katet e markës ose vetëm njëri.</summary>
    void StoreyField(EditView view, string mark)
    {
        if (storeys is not { } st || st.Count <= 1 && !others) return;
        var f = F(Scope, "Vlen për", "Vlen për", FieldKind.Choice); f.Options.Add($"të gjitha katet e {mark}"); f.Options.AddRange(st.Select(x => StoreyOne + x.Name)); view.Fields.Add(f);
    }

    /// <summary>Krahu helikoidal ose me shkelës të kthyer: kryesoret poshtë dhe sipër përgjatë krahut, stafat e mbyllura tërthor.</summary>
    Dictionary<string, string> CurveView(VkProject p, EditView view, CurveDesign cd)
    {
        var c = cd.F; view.Title = $"SHKALLA {cd.Mark}"; view.Section = $"{(c.Helical ? "helikoidale" : "me shkelës të kthyer")} t={Num.Cm(c.T)} B={Num.Cm(c.B)} {c.N}×{Num.Step(c.R)}/{Num.Step(c.G)}"; StoreyField(view, cd.Mark);
        view.Where = (cd.Floors.Count > 1 ? $"{cd.Levels[0]} ÷ {cd.Levels[^1]} ({cd.Floors.Count} kate të njëjta)" : $"{cd.Level} → {cd.LevelTo}") + (cd.Same > cd.Floors.Count ? $", ×{cd.Same}" : "");
        var dias = new[] { 8, 10, 12, 14, 16, 18, 20 };
        view.Fields.Add(F("kryesoret", "Kryesoret poshtë: Ø / hapi (cm)", "Përgjatë krahut", FieldKind.Mesh, "p.sh. Ø12/15", dias));
        view.Fields.Add(F("sipër", "Kryesoret sipër: Ø / hapi (cm)", "Përgjatë krahut", FieldKind.Mesh, "p.sh. Ø10/15, në gjithë krahun", dias));
        view.Fields.Add(F("shpërndarëse", "Stafat e mbyllura: Ø / hapi (cm)", "Tërthore", FieldKind.Mesh, "p.sh. Ø8/15", new[] { 8, 10, 12 }, "Stafat"));
        AddChecks(view, Checker.Run(p, r, Cat.Stair, new HashSet<string>(cd.Ids))); foreach (var w in cd.Warnings.Distinct()) view.Notes.Add(w);
        List<(string, Drawing)> Views(int sc) => new[] { ("Poshtë", StairCurveSheet.Plan(cd, false, sc)), ("Sipër", StairCurveSheet.Plan(cd, true, sc)) }.Concat(StairCurveSheet.Cuts(cd, sc).Select(x => ("", x))).ToList();
        view.Preview = PileSheet.Stack(12, Views(25).Select(x => x.Item2).ToArray()); view.PreviewScale = 25; view.Kg = cd.Weight / Math.Max(1, cd.Same);
        void As(string field, double dia, double s, double need, double have) => view.Fields.First(x => x.Key == field).As.Add(new EditNeed("", $"Ø{dia:0}/{Num.Cm5(s)}", need, have));
        As("kryesoret", cd.DiaB, cd.SB, Math.Max(cd.Forces.LongB, cd.AsMin), cd.AsProvB); As("sipër", cd.DiaT, cd.ST, Math.Max(cd.Forces.LongT, cd.AsMin), cd.AsProvT); As("shpërndarëse", cd.DiaD, cd.SD, Math.Max(cd.Forces.CrossB, cd.Forces.CrossT), cd.AsProvD);
        view.Wide = Shelf(Fit(Views, 25, 30, 40, 50));
        return StairCurve.Chosen(cd);
    }

    /// <summary>Krahu konsol, sharrë ose tërthor dhe pushimi i tij: shufrat e skemës së vet; pushimin e llogarit programi.</summary>
    Dictionary<string, string> FormView(VkProject p, EditView view, FormDesign fm)
    {
        var f = fm.F; view.Title = $"SHKALLA {fm.Mark}" + (fm.IsLanding ? " – PUSHIMI" : ""); view.Section = StairOther.Size(fm) + (fm.IsLanding ? "" : $" {f.N}×{Num.Step(f.R)}/{Num.Step(f.G)}"); if (!fm.IsLanding) StoreyField(view, fm.Mark);
        view.Where = (fm.Floors.Count > 1 ? $"{fm.Levels[0]} ÷ {fm.Levels[^1]} ({fm.Floors.Count} kate të njëjta)" : fm.IsLanding ? $"{fm.Level}, {Num.Level(fm.Landing!.L.Z)}" : $"{fm.Level} → {fm.LevelTo}") + (fm.Same > fm.Floors.Count ? $", ×{fm.Same}" : "");
        var dias = new[] { 8, 10, 12, 14, 16 };
        if (!fm.IsLanding) switch (fm.Form)
        {
            case StairForm.Konsol:
                view.Fields.Add(F("sipër", "Sipër për shkelës: n Ø", "Shkelësi", FieldKind.Bars, "p.sh. 2Ø12, me këmbë në mur", dias, "Sipër në mur")); view.Fields.Add(F("kryesoret", "Poshtë për shkelës: n Ø", "Shkelësi", FieldKind.Bars, "p.sh. 2Ø8", dias, "Poshtë")); view.Fields.Add(F("shpërndarëse", "Stafat e mbyllura: Ø / hapi (cm)", "Shkelësi", FieldKind.Mesh, "p.sh. Ø8/15", new[] { 8, 10 }, "Stafat")); break;
            case StairForm.Sharre:
                view.Fields.Add(F("kryesoret", "Stafat e shkelësit dhe të ngritësit: Ø / hapi (cm)", "Pllaka e palosur", FieldKind.Mesh, "p.sh. Ø12/15", dias, "Stafat")); view.Fields.Add(F("shpërndarëse", "Tërthoret te qoshet: Ø (4 te çdo qoshe)", "Pllaka e palosur", FieldKind.Dia, "p.sh. Ø10", new[] { 8, 10, 12 }, "Te qoshet")); break;
            default:
                view.Fields.Add(F("kryesoret", "Tërthore poshtë, nga muri në mur: Ø / hapi (cm)", "Tërthor", FieldKind.Mesh, "p.sh. Ø10/15", dias, "Tërthore")); view.Fields.Add(F("sipër", "Shufrat U nga muri: Ø / hapi (cm)", "Tërthor", FieldKind.Mesh, "p.sh. Ø10/15", dias, "U nga muri")); view.Fields.Add(F("shpërndarëse", "Përgjatë ecjes: Ø / hapi (cm)", "Përgjatë", FieldKind.Mesh, "p.sh. Ø8/20", new[] { 8, 10, 12 }, "Përgjatë")); break;
        }
        else view.Notes.Add($"Pushimi: {fm.Landing!.Scheme}. Hekurin e tij e zgjedh programi.");
        AddChecks(view, Checker.Run(p, r, Cat.Stair, new HashSet<string>(fm.Ids))); foreach (var w in fm.Warnings.Distinct()) view.Notes.Add(w);
        List<(string, Drawing)> Views(int sc) => StairOtherSheet.Views(fm, sc, sc, fm.Form == StairForm.Sharre ? sc : Math.Max(20, sc / 2)).Select(x => ("", x)).ToList();
        view.Preview = PileSheet.Stack(12, Views(25).Select(x => x.Item2).ToArray()); view.PreviewScale = 25; view.Kg = fm.Weight / Math.Max(1, fm.Same); var ch = StairOther.Chosen(fm);
        // pa As të kërkuar (poshtë te konsoli, stafat kur mjafton betoni) paneli nuk tregon shirit
        void As(string field, double need, double have) { var x = view.Fields.First(x => x.Key == field); if (need > 0) x.As.Add(new EditNeed("", ch[field], need, have, x.Kind == FieldKind.Mesh ? "mm²/m" : "mm²")); }
        if (!fm.IsLanding) { As("kryesoret", fm.AsReqB, fm.AsProvB); if (fm.Form != StairForm.Sharre) As("sipër", fm.AsReqT, fm.AsProvT); As("shpërndarëse", fm.AsReqD, fm.AsProvD); }
        view.Wide = Shelf(Fit(Views, 20, 25, 30, 40, 50)); return fm.IsLanding ? new() : ch;
    }

    /// <summary>Shkalla më e madhe ku pamjet e skedës hyjnë në një dritare me shkrime që lexohen (shkallë më e vogël = shkrimet më të mëdha kundrejt betonit).</summary>
    static List<(string Title, Drawing D)> Fit(Func<int, List<(string Title, Drawing D)>> views, params int[] scales)
    {
        List<(string, Drawing)> l = new(); foreach (int sc in scales) { l = views(sc); var e = Shelf(l).Extents; if (e.W <= 300 && e.H <= 200) break; } return l;
    }

    /// <summary>
    /// Vizatimet pranë njëri-tjetrit me titullin e tyre sipër, në aq shtylla sa të mbushin mirë një dritare të gjerë (secili nën shtyllën më të shkurtër);
    /// <paramref name="put"/> merr vendin ku ra secili.
    /// </summary>
    static Drawing Shelf(IReadOnlyList<(string Title, Drawing D)> l, Action<int, P2>? put = null)
    {
        const double Gap = 14, Aspect = 1.5; double Head = l.Any(x => x.Title.Length > 0) ? 7 : 0; var d = new Drawing("armimi"); if (l.Count == 0) return d;
        var box = l.Select(x => x.D.Extents).ToList();
        // shtylla dhe lartësia ku fillon çdo vizatim kur ka n shtylla
        (List<(int Col, double Y)> At, double[] W, double H) Pack(int n)
        {
            var h = new double[n]; var w = new double[n]; var at = new List<(int, double)>();
            foreach (var b in box) { int c = 0; for (int i = 1; i < n; i++) if (h[i] < h[c] - 0.5) c = i; at.Add((c, h[c])); h[c] += b.H + Head + Gap; w[c] = Math.Max(w[c], b.W); }
            return (at, w, h.Max() - Gap);
        }
        var best = Enumerable.Range(1, l.Count).Select(Pack).MinBy(p => Math.Round(Math.Max(p.W.Sum() + (p.W.Length - 1) * Gap, p.H * Aspect)));
        for (int k = 0; k < l.Count; k++)
        {
            var (c, y) = best.At[k]; double x = best.W.Take(c).Sum() + c * Gap; var off = new P2(x - box[k].MinX, -y - Head - box[k].MaxY);
            if (l[k].Title.Length > 0) d.T(new P2(x, -y), 3, l[k].Title, Layers.Text, HA.Left, VA.Top, 0, true); d.Add(l[k].D, off); put?.Invoke(k, off);
        }
        return d;
    }

    /// <summary>Rampa: kryesoret poshtë, rrjeta e sipërme dhe shpërndarëset; prerja tërthore 1:20 si pamje.</summary>
    Dictionary<string, string> RampView(VkProject p, EditView view)
    {
        var rc = RampDesign.Run(p, r).FirstOrDefault(x => x.Ids.Contains(Id));
        if (rc is null) { view.Notes.Add("Elementi nuk është rampë me pjerrësi (kuotat e konturit)."); view.Title = "RAMPA"; return new(); }
        bool tr = rc.Scheme == RampScheme.Transverse;
        view.Title = $"RAMPA {rc.Mark}";
        view.Section = $"h={Num.Cm(rc.H)} B={Num.Cm(rc.B)} i={rc.SlopeText}%";
        view.Where = $"{Num.Level(rc.ZBot)} → {Num.Level(rc.ZTop)}, skema {rc.SchemeName}";
        var dias = new[] { 10, 12, 14, 16, 20 };
        // te harku: tërthor = radiale (hapi te R jashtë), gjatë = sipas harkut
        bool arc = rc.Arc is not null; string cross = arc ? "radiale, hapi te R jashtë" : "tërthore", along = arc ? "sipas harkut" : "gjatë pjerrësisë";
        if (arc) view.Section += $" R={Num.F((rc.Arc!.Rm - rc.B / 2) / 1000, "0.00")}/{Num.F((rc.Arc.Rm + rc.B / 2) / 1000, "0.00")} m";
        view.Fields.Add(F("kryesoret", $"Kryesoret poshtë ({(tr ? cross : along)}): Ø / hapi (cm)",
                          "Poshtë", FieldKind.Mesh, "p.sh. Ø12/15", dias));
        view.Fields.Add(F("shpërndarëse", $"Shpërndarëse poshtë ({(tr ? along : cross)})", "Poshtë", FieldKind.Mesh, "≥ 20 % dhe ≥ Ø10/20", dias));
        view.Fields.Add(F("sipër", tr ? $"Sipër {(arc ? "radiale" : "tërthore")} (me këmbë në mur): Ø / hapi (cm)" : $"Sipër {along}: Ø / hapi (cm)", "Sipër", FieldKind.Mesh, "rrjetë e plotë ≥ Ø10/20", dias));
        if (!rc.Prof.FromModel)
        {
            view.Fields.Add(F("kalimi poshtë", "Kalimi poshtë: gjatësia (cm)", "Kalimet (makina të mos prekë)", FieldKind.Spacing, "0 = pa kalim; zakonisht 300"));
            view.Fields.Add(F("kalimi sipër", "Kalimi sipër: gjatësia (cm)", "Kalimet (makina të mos prekë)", FieldKind.Spacing, "0 = pa kalim; zakonisht 300"));
            view.Fields.Add(F("pjerrësia e kalimit", "Pjerrësia e kalimit (%)", "Kalimet (makina të mos prekë)", FieldKind.Spacing, "gjysma e pjerrësisë së mesit; mesi llogaritet vetë"));
        }
        AddChecks(view, Checker.Run(p, r, Cat.Slab, rc.Ids.ToHashSet()));
        foreach (var w in rc.Warnings) view.Notes.Add(w);
        view.Preview = RampSheet.PanelView(rc, r);
        view.PreviewScale = 20; view.Kg = rc.Weight;
        Need(view, "kryesoret", OS(rc.DiaM, rc.SM), Math.Max(rc.AsReq, rc.AsMin), rc.AsProvM); Need(view, "sipër", OS(rc.DiaT, rc.ST), rc.AsTopReq, rc.AsProvT); Need(view, "shpërndarëse", OS(rc.DiaD, rc.SD), Math.Max(0.2 * rc.AsProvM, 392.7), Urim.Area(rc.DiaD) * 1000 / rc.SD);
        int scale = 20; var shown = Fit(k => RampSheet.BenchViews(rc, r, scale = k), 20, 25, 30, 40); int last = shown.Count - 1;
        view.Wide = Shelf(shown, (i, off) =>
        {
            // te profili kalimet tërhiqen: pika ku mbaron kalimi, në planin e rampës
            if (i != last || rc.Prof.FromModel || rc.Prof.Count < 2) return; double max = Math.Min(600, rc.Lh / 20);
            void Grip(string field, string name, P2 at, double sg, double now) => view.Handles.Add(new EditHandle(field, name, at * (0.2 / scale) + off, new P2(sg, 0), now / 10, scale / 2.0, 0, max));
            if (rc.Prof.First < rc.IMax - 1e-6) Grip("kalimi poshtë", "Kalimi poshtë", rc.Prof.Top[1], 1, rc.Prof.Top[1].X); if (rc.Prof.Last < rc.IMax - 1e-6) Grip("kalimi sipër", "Kalimi sipër", rc.Prof.Top[^2], -1, rc.Lh - rc.Prof.Top[^2].X);
        });
        return p.Chosen.GetValueOrDefault(Kind + ":" + Id) ?? new();
    }

    /// <summary>Pishina: vertikalet e të dy faqeve, horizontalet, rrjetat e fundit; prerja b-b 1:25 si pamje.</summary>
    Dictionary<string, string> PoolView(VkProject p, EditView view)
    {
        var pc = PoolDesign.Run(p, r).FirstOrDefault(x => x.Id == Id || x.WallIds.Contains(Id));
        if (pc is null) { view.Notes.Add($"Pishina nuk projektohet: {(p.Elements.FirstOrDefault(e => e.Id == Id && PoolDesign.IsPoolSlab(e)) is { } ps ? PoolDesign.Why(p, ps) : "duhen fundi PISHINË dhe 4 mure mbi të")}."); view.Title = "PISHINA"; return new(); }
        view.Title = $"PISHINA {pc.Mark}";
        view.Section = $"{pc.Lx / 1000:0.00}×{pc.Ly / 1000:0.00} m, H={Num.Cm(pc.H)} hw={pc.TText} hb={Num.Cm(pc.Hb)}";
        view.Where = $"fundi {Num.Level(pc.ZBot)}, uji {Num.Level(pc.ZBot + pc.Hw)}, wk1 = {pc.Wk1:0.00} mm";
        var dias = new[] { 12, 14, 16, 20 };
        view.Fields.Add(F("vertikale ujë", "Vertikalet, faqja e ujit (fitila L): Ø / hapi (cm)", "Muret", FieldKind.Mesh, "p.sh. Ø12/15", dias));
        view.Fields.Add(F("vertikale dhé", "Vertikalet, faqja e dheut: Ø / hapi (cm)", "Muret", FieldKind.Mesh, "p.sh. Ø12/15", dias));
        view.Fields.Add(F("horizontale", "Horizontalet (të dy faqet, shtresa e jashtme)", "Muret", FieldKind.Mesh, "≥ As,min kundër ngurtësimit, hapi ≤ 15", dias));
        view.Fields.Add(F("fundi poshtë", "Fundi: rrjeta e poshtme X/Y", "Fundi", FieldKind.Mesh, "p.sh. Ø12/12.5", dias));
        view.Fields.Add(F("fundi sipër", "Fundi: rrjeta e sipërme X/Y (këmbë lart në mur)", "Fundi", FieldKind.Mesh, "p.sh. Ø12/12.5", dias));
        AddChecks(view, Checker.Run(p, r, Cat.Slab, new HashSet<string> { pc.Id }));
        foreach (var w in pc.Warnings) view.Notes.Add(w);
        view.Preview = PoolSheet.SectionView(pc, r);
        view.PreviewScale = 25; view.Kg = pc.Weight; view.Wide = Shelf(Fit(k => PoolSheet.BenchViews(pc, r, k), 25, 30, 40, 50));
        double fyd = r.Fyd, dB = pc.Hb - pc.CB - 14, dT = pc.Hb - pc.CT - 14; void P(string field, double d, double s, double need) => Need(view, field, OS(d, s), need, pc.Area(d, s));
        P("vertikale ujë", pc.DiaVW, pc.SVW, Math.Max(pc.AsReqW, pc.AsMinWall)); P("vertikale dhé", pc.DiaVE, pc.SVE, Math.Max(pc.AsReqE, pc.AsMinWall)); P("horizontale", pc.DiaH, pc.SH, pc.AsMinWall);
        P("fundi poshtë", pc.DiaBB, pc.SBB, Math.Max(pc.AsMinBot, pc.MA * 1e6 / (0.9 * dB * fyd))); P("fundi sipër", pc.DiaBT, pc.SBT, Math.Max(pc.AsMinBot, pc.MB * 1e6 / (0.9 * dT * fyd)));
        return p.Chosen.GetValueOrDefault(Kind + ":" + pc.Id) ?? new();
    }

    /// <summary>Gropa e ashensorit: U-të e fundit, sythet e mureve dhe gjatësoret; prerja a-a e armimit 1:25 si pamje.</summary>
    Dictionary<string, string> PitView(VkProject p, EditView view)
    {
        var pd = PitDesign.Run(p, r).FirstOrDefault(x => x.Ids.Contains(Id));
        if (pd is null) { view.Notes.Add("Elementi nuk është gropë ashensori."); view.Title = "GROPA"; return new(); }
        view.Title = $"GROPA {pd.Mark}";
        view.Section = $"{Num.Cm(pd.X1 - pd.X0)}x{Num.Cm(pd.Y1 - pd.Y0)}, fundi t={Num.Cm(pd.Tf)}, muret t={Num.Cm(pd.Tw)}";
        view.Where = $"fundi {Num.Level(pd.Zf)}" + (pd.Same > 1 ? $", {pd.Same} copë të njëjta" : "");
        var dias = new[] { 12, 14, 16, 18, 20, 22, 25 };
        view.Fields.Add(F("fundi", "U-të e fundit (poshtë e sipër) X/Y: Ø / hapi (cm)", "Fundi", FieldKind.Mesh, "p.sh. Ø16/15", dias));
        view.Fields.Add(F("muret", "Sythet e mureve (vertikalet): Ø / hapi (cm)", "Muret", FieldKind.Mesh, "p.sh. Ø14/15", dias));
        view.Fields.Add(F("gjatësoret", "Gjatësoret e mureve: Ø / hapi (cm)", "Muret", FieldKind.Mesh, "p.sh. Ø12/20", dias));
        TypeScope(view, pd.Mark, pd.Ids, pd.Same); Need(view, "fundi", OS(pd.DU, pd.SU), pd.AsFloorReq, pd.AsFloorProv); Need(view, "muret", OS(pd.DL, pd.SL), pd.AsWallReq, pd.AsWallProv);
        view.Kg = pd.Weight / Math.Max(1, pd.Same); view.Wide = Shelf(Fit(k => PitSheet.BenchViews(pd, k), 25, 30, 40));
        view.Checks.AddRange(SlabChecks.FromText(pd.Checks, "EC2 6.1, 9.6.3"));
        foreach (var w in pd.Warnings) view.Notes.Add(w);
        view.Preview = PitSheet.RebarView(pd, r);
        view.PreviewScale = 25;
        return p.Chosen.GetValueOrDefault(Kind + ":" + Id) ?? new();
    }

    /// <summary>Pilota: gjatësoret, sa vazhdojnë poshtë zonës së kokës dhe spiralja; prerja e kokës 1:20 si pamje.</summary>
    Dictionary<string, string> PileView(VkProject p, EditView view)
    {
        var pd = PileDesign.Run(p, r).Piles.FirstOrDefault(x => x.Ids.Contains(Id));
        if (pd is null) { view.Notes.Add("Elementi nuk është pilotë."); view.Title = "PILOTA"; return new(); }
        view.Title = $"PILOTA {pd.Mark}";
        view.Section = $"Ø{Num.Cm(pd.D)}, L={pd.L / 1000:0.00} m".Replace(',', '.').Replace(". L", ", L");
        view.Where = (pd.CapMark.Length > 0 ? $"nën {pd.CapMark}, " : "") + $"{Num.Level(pd.ZHead)} → {Num.Level(pd.ZTip)}" + (pd.Same > 1 ? $", {pd.Same} copë" : "");
        view.Fields.Add(F("gjatësoret", "Gjatësoret në zonën e kokës: n Ø", "Gjatësoret", FieldKind.Bars, "p.sh. 12Ø20", r.PileDia.Select(x => (int)x)));
        view.Fields.Add(F("poshtë", "Sa shufra vazhdojnë poshtë zonës së kokës", "Gjatësoret", FieldKind.Count, "gjysma kur As mjafton"));
        view.Fields.Add(F("spiralja", "Spiralja: Ø / kritike / jashtë (cm)", "Spiralja", FieldKind.Stirrups, "p.sh. Ø8/15/25", new[] { 8, 10, 12, 14 }));
        TypeScope(view, pd.Mark, pd.Ids, pd.Same); double one = Urim.Area(pd.Dia); Need(view, "gjatësoret", $"{pd.NHead}Ø{pd.Dia:0}", pd.AsHead, pd.NHead * one, "mm²"); Need(view, "poshtë", $"{pd.NLow}Ø{pd.Dia:0}", pd.AsLow, pd.NLow * one, "mm²");
        view.Kg = pd.Weight / Math.Max(1, pd.Same); view.Wide = Shelf(Fit(k => PileSheet.BenchViews(pd, r, k), 10, 15, 20));
        view.Checks.AddRange(SlabChecks.FromText(pd.Checks, "EC2 9.8.5, EC8-1 5.8.4"));
        foreach (var w in pd.Warnings) view.Notes.Add(w);
        if (pd.Fail && view.Checks.All(c => c.Ok))
            view.Checks.Add(new("Gjatësoret dhe spiralja", "EC2 9.8.5", pd.Warnings.FirstOrDefault() ?? "", "", false, "shiko shënimet"));
        view.Preview = PileSheet.SectionView(pd);
        view.PreviewScale = 20;
        return p.Chosen.GetValueOrDefault(Kind + ":" + Id) ?? new();
    }

    /// <summary>Koka mbi pilota: rrjeta, brezat e tërheqëseve dhe kurora; plani i shufrave të poshtme 1:25 si pamje.</summary>
    Dictionary<string, string> CapView(VkProject p, EditView view)
    {
        var (piles, caps) = PileDesign.Run(p, r); var cd = caps.FirstOrDefault(x => x.Ids.Contains(Id));
        if (cd is null) { view.Notes.Add("Elementi nuk është kokë pilotash."); view.Title = "KOKA"; return new(); }
        view.Title = $"KOKA {cd.Mark}";
        view.Section = $"{Num.Cm(cd.Bounds.W)}x{Num.Cm(cd.Bounds.H)} h={Num.Cm(cd.H)}, {cd.Layout}";
        view.Where = $"mbi {cd.PileMark}" + (cd.Same > 1 ? $", {cd.Same} copë të njëjta" : "");
        var dias = r.CapDia.Select(x => (int)x).ToArray();
        foreach (var g in cd.Bands.GroupBy(b => b.Kind))
            view.Fields.Add(F("brezi " + g.Key, g.Key == "anë" ? "Brezat anash (3 pilota): n Ø për brez" : $"Brezat {g.Key} mbi pilota: n Ø për brez", "Tërheqëset", FieldKind.Bars,
                              $"T = {g.Max(b => b.T):0} kN", dias));
        view.Fields.Add(F("rrjeta", "Rrjeta poshtë e sipër në U: Ø / hapi (cm)", "Rrjeta", FieldKind.Mesh, "p.sh. Ø12/20", new[] { 10, 12, 14, 16 }));
        view.Fields.Add(F("kurora", "Kurora anësore: Ø / hapi (cm)", "Rrjeta", FieldKind.Mesh, "p.sh. Ø10/20", new[] { 8, 10, 12, 14 }));
        TypeScope(view, cd.Mark, cd.Ids, cd.Same); foreach (var g in cd.Bands.GroupBy(b => b.Kind)) { var b = g.MaxBy(x => x.T)!; Need(view, "brezi " + g.Key, $"{b.N}Ø{b.Dia:0}", b.T * 1000 / r.Fyd, b.N * Urim.Area(b.Dia), "mm²"); }
        view.Kg = cd.Weight / Math.Max(1, cd.Same); view.Wide = Shelf(Fit(k => PileSheet.BenchViews(cd, r, piles, k), 25, 30, 40, 50));
        view.Checks.AddRange(SlabChecks.FromText(cd.Checks, "EC2 6.5, 9.8.1"));
        foreach (var w in cd.Warnings) view.Notes.Add(w);
        if (cd.Fail && view.Checks.All(c => c.Ok))
            view.Checks.Add(new("Koka", "EC2 9.8.1", cd.Warnings.FirstOrDefault() ?? "", "", false, "shiko shënimet"));
        view.Preview = PileSheet.PlanView(cd, r);
        view.PreviewScale = 25;
        return p.Chosen.GetValueOrDefault(Kind + ":" + Id) ?? new();
    }

    /// <summary>Soleta me traveta: shtesa poshtë (Poz. 2), monkonat (Poz. 4) dhe rrjeta (Poz. 5); prerja gjatë brinjës 1:20 si pamje.</summary>
    Dictionary<string, string> JoistView(VkProject p, EditView view)
    {
        var floors = JoistDesign.Run(p, r);
        bool Mine(JoistPanel x) => x.Key == key || x.Twins.Contains(key) || part.Length == 0 && (x.S.Id == Id || x.Twins.Any(t => t.StartsWith(Id + "|")));
        var jf = floors.FirstOrDefault(f => f.Panels.Any(Mine));
        var pn = jf?.Panels.First(Mine);
        if (jf is null || pn is null) { view.Notes.Add("Soleta me traveta nuk u gjet në një panel të mbyllur nga trarë ose mure."); view.Title = "SOLETA ME TRAVETA"; return new(); }
        var t = jf.Types.First(x => x.Panels.Contains(pn));
        twins = pn.Twins.Append(pn.Key).Where(k => part.Length > 0 && k != key).ToList();
        parts = jf.Panels.Count(x => x.S.Id == pn.S.Id);
        view.Title = $"SOLETA ME TRAVETA {t.Mark} – {jf.Name}";
        view.Section = $"h={Num.Cm(pn.H)} ({Num.Cm(pn.Hb)}+{Num.Cm(pn.Top)}), i={pn.I / 10:0.#}, {(pn.Cross ? "e kryqëzuar" : "një drejtim")}";
        view.Where = string.Join("; ", pn.Dirs.Select(d => $"ln={Num.Cm(d.Ln)} {d.EndName(0)}/{d.EndName(1)}, {d.Ribs} brinjë"));
        var dias = new[] { 10, 12, 14, 16 };
        bool pre = pn.R.JoistPrecast;
        view.Fields.Add(F("poshtë", pre ? "Shtesa poshtë për brinjë (mbi travetën)" : "Shufrat poshtë për brinjë", "Brinja", FieldKind.Bars, pre ? "p.sh. 1Ø12; bosh = sipas programit" : "p.sh. 2Ø14; bosh = sipas programit", dias));
        view.Fields.Add(F("sipër", "Shufrat sipër te mbështetjet për brinjë", "Brinja", FieldKind.Bars, "p.sh. 2Ø12", dias));
        if (pn.Zones.Count > 0) view.Fields.Add(F("konsola", "Shufrat sipër te cepi i lirë (konsol) për brinjë", "Brinja", FieldKind.Bars, "p.sh. 2Ø16", dias));
        if (!pre) view.Fields.Add(F("stafat", "Stafat Ø / te mbështetja / mesi (cm)", "Brinja", FieldKind.Stirrups, pn.Cross ? "bosh = një për çdo bllok; p.sh. Ø8/10/31" : "p.sh. Ø8/25 ose Ø8/10/25", new[] { 6, 8, 10 }));
        view.Fields.Add(F("rrjeta", "Rrjeta e shtresës Ø / hapi (cm)", "Shtresa", FieldKind.Mesh, "Ø6/20 ose Ø8/20 (sizmike)", new[] { 6, 8, 10 }));
        if (part.Length > 0) TypeScope(view, t.Mark, JoistKeys(t), t.Panels.Count, "panele");
        // paneli i hapur: kontrollet e tij; gjithë soleta: të gjitha tipet e saj
        if (part.Length > 0) view.Checks.AddRange(pn.Checks);
        else AddChecks(view, Checker.Run(p, r, Cat.Slab, new HashSet<string> { Id }));
        foreach (var w in pn.Warnings) view.Notes.Add(w);
        view.Preview = JoistSheet.RibView(p, r, jf, t);
        view.PreviewScale = 20; view.Wide = Shelf(Fit(k => JoistSheet.BenchViews(p, jf, t, k), 15, 20, 25, 30));
        foreach (var (dr, i) in pn.Dirs.Select((d, i) => (d, i)))
        {
            string at = pn.Dirs.Count > 1 ? $"drejtimi {i + 1}" : ""; Need(view, "poshtë", dr.BotText, dr.AsBot, dr.AsBotProv, "mm²", at);
            int k = dr.AsTop[1] - dr.AsTopProv(1) > dr.AsTop[0] - dr.AsTopProv(0) ? 1 : 0; if (dr.Top[k].N > 0) Need(view, "sipër", dr.TopText(k), dr.AsTop[k], dr.AsTopProv(k), "mm²", at);
        }
        foreach (var z in pn.Zones) if (z.Tip >= 0 && z.Top[1 - z.Tip].N > 0) Need(view, "konsola", z.TopText(1 - z.Tip), z.AsTop[1 - z.Tip], z.AsTopProv(1 - z.Tip), "mm²");
        return p.Chosen.GetValueOrDefault(Kind + ":" + pn.Key) ?? new();
    }

    Dictionary<string, string> FootingView(VkProject p, EditView view)
    {
        var (pads, strips) = Footings.Run(p, r);
        var fd = pads.Concat(strips).FirstOrDefault(x => x.Ids.Contains(Id));
        if (fd is null) { view.Notes.Add("Elementi nuk është themel i veçuar ose shirit."); view.Title = "THEMELI"; return new(); }
        view.Title = $"THEMELI {fd.Mark} ({fd.Kind})";
        view.Section = fd.IsStrip ? $"B={Num.Cm(fd.Lv)} h={Num.Cm(fd.H)}" : $"{Num.Cm(fd.Lu)}x{Num.Cm(fd.Lv)} h={Num.Cm(fd.H)}";
        view.Where = fd.Same > 1 ? $"{fd.Same} copë të njëjta" : "";
        var dias = r.FootDia;
        if (fd.IsStrip)
        {
            view.Fields.Add(F("tërthore", "Tërthore poshtë Ø / hapi (cm)", "Poshtë", FieldKind.Mesh, "p.sh. Ø12/15", dias));
            view.Fields.Add(F("gjatësore", "Gjatësore (shpërndarëse)", "Poshtë", FieldKind.Bars, "p.sh. 6Ø12", dias));
        }
        else
        {
            view.Fields.Add(F("poshtë u", "Poshtë, drejtimi i gjatë: Ø / hapi (cm)", "Rrjeta e poshtme", FieldKind.Mesh, "p.sh. Ø14/15", dias));
            view.Fields.Add(F("poshtë v", "Poshtë, drejtimi i shkurtër: Ø / hapi (cm)", "Rrjeta e poshtme", FieldKind.Mesh, "p.sh. Ø14/15", dias));
            view.Fields.Add(F("sipër", "Rrjeta e sipërme Ø / hapi (cm)", "Rrjeta e sipërme", FieldKind.Mesh, "p.sh. Ø12/20; pa vlerë = sipas programit", dias));
        }
        TypeScope(view, fd.Mark, fd.Ids, fd.Same); view.Kg = fd.Weight / Math.Max(1, fd.Same); double A(double d, double s) => s > 0 ? Urim.Area(d) * 1000 / s : 0;
        if (fd.IsStrip) Need(view, "tërthore", OS(fd.DiaV, fd.SV), fd.AsReqV, A(fd.DiaV, fd.SV)); else { Need(view, "poshtë u", OS(fd.DiaU, fd.SU), fd.AsReqU, A(fd.DiaU, fd.SU)); Need(view, "poshtë v", OS(fd.DiaV, fd.SV), fd.AsReqV, A(fd.DiaV, fd.SV)); }
        AddChecks(view, Checker.Run(p, r, Cat.Foundation, new HashSet<string> { Id }));
        foreach (var w in fd.Warnings) view.Notes.Add(w);
        var tie = new Dictionary<string, string>();
        Drawing d;
        view.Wide = Shelf(fd.IsStrip ? Fit(k => FootingSheet.BenchViews(p, fd, r, k), 10, 15, 20, 25) : Fit(k => FootingSheet.BenchViews(p, fd, r, k), 20, 25, 30, 40, 50));
        if (fd.IsStrip) d = FootingSheet.StripSection(fd, r, 20);
        else
        {
            d = new Drawing("themeli");
            var pl = FootingSheet.Plan(p, fd, r, 25, tie, false);
            var (va, _) = FootingSheet.CutLines(fd);
            var se = FootingSheet.Section(fd, r, true, va, 25, tie, false);
            var bp = pl.Extents; var bs = se.Extents;
            d.Add(pl, new P2(-bp.MinX, -bp.MaxY));
            d.Add(se, new P2(-bs.MinX, -bp.H - 12 - bs.MaxY));
        }
        view.Preview = d;
        view.PreviewScale = fd.IsStrip ? 20 : 25;
        return p.Chosen.GetValueOrDefault(Kind + ":" + Id) ?? new();
    }
}
