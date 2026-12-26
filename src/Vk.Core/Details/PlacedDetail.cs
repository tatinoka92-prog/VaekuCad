using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using Vk.Core.Analysis;
using Vk.Core.Drawing;
using Vk.Core.Rules;

namespace Vk.Core.Details;

using Dwg = Vk.Core.Drawing.Drawing;

/// <summary>
/// Një detaj i vendosur në një fletë. Mban vetëm zgjedhjet: cili detaj, ku, në çfarë shkalle, nga cili element i merr përmasat dhe çfarë ka
/// shkruar përdoruesi; vizatimi del sërish me çdo ndërtim të fletës (<see cref="DetailSources"/>).
/// </summary>
public sealed class PlacedDetail
{
    public const string Block = "detaj ";
    /// <summary>"d3": i vetëm te projekti; blloku në fletë quhet "detaj d3".</summary>
    public string Id { get; set; } = "";
    /// <summary>Kodi te biblioteka ("T-01"), ose ai i një detaji të ruajtur nga përdoruesi ("VE-1").</summary>
    public string Detail { get; set; } = "";
    /// <summary>Lloji dhe çelësi i fletës ku rri: "K-D" + faqja, ose "K-B" + "T3".</summary>
    public string Kind { get; set; } = DetailSheet.Kind;
    public string Sheet { get; set; } = "";
    /// <summary>Elementet e fletës kur u vendos: kur fletët bashkohen ndryshe, detaji shkon me elementin e parë të vet.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Atoms { get; set; }
    /// <summary>Cepi lart-majtas i detajit (me titullin) nga cepi lart-majtas i fushës së vizatimit, mm letre; null = vendin e gjen programi.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? X { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Y { get; set; }
    /// <summary>Formati i fletës kur u vendos: në një format tjetër vendi kërkohet sërish.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? On { get; set; }
    /// <summary>Shkalla; null = ajo e detajit.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Scale { get; set; }
    /// <summary>Shkalla që i kishte zgjedhur programi kur vendet e fletës u caktuan me maus: figura nuk ndryshon madhësi nën dorë.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Kept { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Title { get; set; }
    /// <summary>Përmasat e shkruara me dorë; të tjerat vijnë nga projekti.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, double>? Values { get; set; }
    /// <summary>Nga cili element merren: "tra" → "T3"; bosh = me përmasat e detajit, pa zë = programi e zgjedh vetë.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<string, string>? From { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool NoDims { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool NoLabels { get; set; }

    [JsonIgnore] public string Name => Block + Id;
    /// <summary>E ka vënë programi dhe askush s'e ka prekur: ndjek projektin (gropa me pilota → me skarpatë), përndryshe rri si është.</summary>
    [JsonIgnore] internal bool Untouched => Id == AutoId(Detail) && X is null && Scale is null && Kept is null && string.IsNullOrEmpty(Title) && Values is not { Count: > 0 } && From is not { Count: > 0 } && !NoDims && !NoLabels;
    internal static string AutoId(string detail) => "g" + detail;
    public PlacedDetail Copy() => JsonSerializer.Deserialize<PlacedDetail>(JsonSerializer.Serialize(this, VkJson.Options), VkJson.Options)!;
}

/// <summary>Një fletë K-D me detaje. Pa vende të caktuara me maus, programi i rreshton vetë dhe zgjedh formatin më të vogël.</summary>
public sealed class DetailPage
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "DETAJE KONSTRUKTIVE";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Format { get; set; }
    /// <summary>Faqja e detajeve të gërmimit: del vetë me fletët K-GR sa kohë që ka një gropë, me detajet që i duhen mbrojtjes së saj.</summary>
    public const string Dig = "GR";
    /// <summary>Faqe e gërmimit: ajo që del vetë, ose vazhdimi i saj që përdoruesi e bëri fletë më vete ("GR2").</summary>
    [JsonIgnore] public bool IsDig => Id.StartsWith(Dig, StringComparison.Ordinal);
    /// <summary>Përdoruesi nuk e do këtë fletë (faqja që del vetë nuk hiqet, fiket).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Off { get; set; }
    /// <summary>Detajet e programit që hoqi përdoruesi: nuk kthehen më vetë.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<string>? Skip { get; set; }
    public DetailPage Copy() => new() { Id = Id, Title = Title, Format = Format, Off = Off, Skip = Skip?.ToList() };
}

/// <summary>Detaj i ruajtur nga përdoruesi nga një fletë e tij: vizatimi siç ishte, në shkallën e vet. Rri te projekti dhe te biblioteka e kompjuterit.</summary>
public sealed class OwnDetail
{
    public const string Cat = "Të miat";
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Shkalla e shkruar nën titull ("1:20"); bosh = pa shkallë.</summary>
    public string Scale { get; set; } = "";
    /// <summary>Vizatimi në mm letre, i ngjeshur.</summary>
    public string Data { get; set; } = "";
    [JsonIgnore] public DetailEntry Entry => entry ??= Make();
    DetailEntry? entry;
    DetailEntry Make()
    {
        var d = Draw(); int sc = Scale.StartsWith("1:", StringComparison.Ordinal) && int.TryParse(Scale[2..], out int s) && s > 0 ? s : 1;
        return new() { Id = Id, Cat = Cat, Name = Name, Scale = sc, Own = true, About = "I ruajtur nga ti: del siç ishte, në shkallën e vet.", Inputs = Array.Empty<Library.LibInput>(), Draw = (p, _) => p.Raw(d) };
    }
    Dwg Draw() { using var m = new MemoryStream(Convert.FromBase64String(Data)); using var z = new BrotliStream(m, CompressionMode.Decompress); return SheetPack.ReadDrawing(z); }

    /// <summary>Blloqet e zgjedhura të një flete si një detaj i vetëm.</summary>
    public static OwnDetail? From(Sheet s, IReadOnlyCollection<string> blocks, string name, string scale = "")
    {
        var d = new Dwg("detaj"); foreach (var i in s.Content.Items) if (i.Blk is { } b && blocks.Contains(b, StringComparer.OrdinalIgnoreCase) && !Heading(s, b, i)) d.Items.Add(i with { Blk = null, Ref = null, Note = null }); if (d.Items.Count == 0) return null;
        d = d.Normalized(); using var m = new MemoryStream(); using (var z = new BrotliStream(m, CompressionLevel.Optimal, true)) SheetPack.WriteDrawing(z, d);
        return new() { Name = name, Scale = scale, Data = Convert.ToBase64String(m.ToArray()) };
    }

    /// <summary>Numri në rreth, titulli dhe shkalla e një detaji të vendosur: detaji i ri i merr të vetat.</summary>
    static bool Heading(Sheet s, string blk, Prim i)
    {
        if (!blk.StartsWith(PlacedDetail.Block, StringComparison.Ordinal)) return false; bool Nr(Circle c) => c.R == DetailFigure.R && c.Layer == Layers.Bar; if (i is Circle q) return Nr(q); if (i is not Text t) return false;
        return t.Layer == Layers.Title || t.S.StartsWith("SH. 1:", StringComparison.Ordinal) || s.Content.Items.OfType<Circle>().Any(c => c.Blk == i.Blk && Nr(c) && (c.C - t.At).Len < DetailFigure.R);
    }

    /// <summary>Detajet e ruajtura te kompjuteri (një skedar për secilin); skedarët e dëmtuar kapërcehen.</summary>
    public static List<OwnDetail> Load(string dir)
    {
        var l = new List<OwnDetail>(); if (!Directory.Exists(dir)) return l;
        foreach (var f in Directory.EnumerateFiles(dir, "VE-*.json").OrderBy(f => f, NaturalComparer.Instance)) try { if (JsonSerializer.Deserialize<OwnDetail>(File.ReadAllText(f), VkJson.Options) is { Id.Length: > 0 } d && d.Entry.Build(new DetailValues(d.Entry)).Items.Count > 0) l.Add(d); } catch (Exception e) when (e is JsonException or IOException or FormatException or InvalidDataException or UnauthorizedAccessException) { }
        return l;
    }
    public void Save(string dir)
    {
        Directory.CreateDirectory(dir); if (Id.Length == 0) { int n = 1; while (File.Exists(Path.Combine(dir, $"VE-{n}.json"))) n++; Id = $"VE-{n}"; }
        File.WriteAllText(Path.Combine(dir, Id + ".json"), JsonSerializer.Serialize(this, VkJson.Options));
    }
    public static void Delete(string dir, string id) { if (id.StartsWith("VE-", StringComparison.Ordinal) && int.TryParse(id[3..], out _)) File.Delete(Path.Combine(dir, id + ".json")); }
}

/// <summary>Detaji i vizatuar me titullin e vet, gati për fletën.</summary>
public sealed record DetailFigure(PlacedDetail Placed, DetailEntry Entry, Dwg Body, string Title, string Scale)
{
    public const double Head = 11, R = 3.1;
    public double W => Math.Max(Body.Extents.W, 2 * R + 3 + Math.Max(Math.Min(60, TextMetrics.Width(Title, 3, true)), 20));
    IReadOnlyList<string> Lines => lines ??= TitleBlock.Wrap(Title, Math.Max(Body.Extents.W, 66) - 2 * R - 3, 3, true);
    IReadOnlyList<string>? lines;
    public double Top => Head + (Lines.Count - 1) * 4.4;
    public double H => Body.Extents.H + Top;

    /// <summary>Vizatimi me cepin poshtë-majtas te zeroja: rrethi i kuq me numrin, titulli, shkalla dhe poshtë detaji.</summary>
    public Dwg Draw(string nr)
    {
        var d = new Dwg(Placed.Name); var b = Body.Extents; double h = H; d.Add(Body, new P2(-b.MinX, -b.MinY)); var c = new P2(R, h - R); d.Add(new Circle(c, R, Layers.Bar)); d.T(c, nr.Length > 2 ? 1.9 : nr.Length > 1 ? 2.4 : 3, nr, Layers.Bar, HA.Center, VA.Middle, 0, true);
        double x = 2 * R + 3, y = h - 0.6; foreach (var l in Lines) { d.T(new P2(x, y), 3, l, Layers.Title, HA.Left, VA.Top, 0, true); y -= 4.4; }
        if (Scale.Length > 0) d.T(new P2(x, y), 2, "SH. " + Scale, Layers.Text, HA.Left, VA.Top); return d;
    }
}
