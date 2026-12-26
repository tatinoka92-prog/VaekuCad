using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Vk.Core.Drawing;
using Vk.Core.Rules;
using Vk.Core.Sources;

namespace Vk.Core.Edit;

/// <summary>Ndryshimet e një paneli armimi që përdoruesi nuk i kishte ruajtur ende; <paramref name="Beams"/>, <paramref name="Walls"/> dhe <paramref name="Slabs"/> = armimi i vizatuar te "Armimi" i traut, i murit ose i soletave, <paramref name="Columns"/> = katet e tjera të kolonës.</summary>
public sealed record PanelDraft(string Kind, string Ref, string Title, Dictionary<string, string> Values, List<HandBeam>? Beams = null, ColumnCarry? Columns = null, List<HandWall>? Walls = null, List<HandSlab>? Slabs = null);

/// <summary>Ndryshimet e planit të strukturave që përdoruesi nuk i kishte ruajtur ende.</summary>
public sealed record PlanDraft(PlanFile File, PlanNotes Notes);

/// <summary>Gjendja e punës: cili projekt është i hapur, nga kush, çfarë është ruajtur te skedari dhe çfarë ka mbetur në dritare.</summary>
public sealed class WorkState
{
    public string Name { get; set; } = "";
    /// <summary>Skedari .vaeku; null = projekti nuk ka ende skedar.</summary>
    public string? File { get; set; }
    public string? Demo { get; set; }
    /// <summary>Projekti i hapur drejt nga burimi: skedarët mbeten te dosja e tyre dhe këtu ka vetëm ndryshimet e paruajtura të dritareve.</summary>
    public string? LinkRevit { get; set; }
    public string? LinkMidas { get; set; }
    [JsonIgnore] public bool Linked => LinkRevit is not null || LinkMidas is not null;
    /// <summary>Përmbajtja e skedarit .vaeku te ruajtja ose hapja e fundit (<see cref="WorkFolder.Stamp"/>); "" = asnjëherë.</summary>
    public string SavedStamp { get; set; } = "";
    /// <summary>Koha e skedarit .vaeku në disk te ruajtja ose hapja e fundit: një tjetër e ka ndryshuar kur nuk përputhet.</summary>
    public DateTime? FileTime { get; set; }
    public DateTime At { get; set; }
    public int Pid { get; set; }
    public DateTime Started { get; set; }
    public PanelDraft? Panel { get; set; }
    public PlanDraft? Plan { get; set; }
}

/// <summary>
/// Dosja e punës e një projekti të hapur (%LOCALAPPDATA%\VAEKU\Punimi\…): kopja e modelit dhe e ndryshimeve të ruajtura te dritaret, me të
/// njëjtët emra si pranë vk_cad.json. Çdo ruajtje te dritaret bie menjëherë këtu, prandaj pas një mbylljeje të papritur dosja ka gjithçka
/// përveç asaj që ishte ende në dritare; atë e shkruan ruajtja automatike te <see cref="State"/>.
/// </summary>
public sealed class WorkFolder
{
    public const string RevitName = "vk_cad.json", MidasName = "midas", StateName = "gjendja.json";
    /// <summary>Skedarët e ndryshimeve pranë modelit.</summary>
    public static readonly string[] Side = { "vk_manual.json", PlanFile.FileName, RuleStore.FileName, ProjectFile.FileName, SheetsName, Sources.MidasMap.FileName, Sources.MidasForces.FileName, Report.ReportInput.FileName };
    public const string SheetsName = "vk_fletet.json";

    public string Dir { get; }
    public WorkState State { get; private set; }

    WorkFolder(string dir, WorkState state) { Dir = dir; State = state; }

    public string? Revit => Path.Combine(Dir, RevitName) is var f && System.IO.File.Exists(f) ? f : null;
    public string? Midas => Path.Combine(Dir, MidasName) is var d && Directory.Exists(d) && Directory.EnumerateFiles(d, "*.json").Any() ? d : null;

    // ------------------------------------------------------------------------------------------------ hapja, mbyllja

    /// <summary>Një dosje e re, bosh, për procesin që po punon.</summary>
    public static WorkFolder Create(string root, WorkState? state = null)
    {
        Directory.CreateDirectory(root);
        for (int i = 0; ; i++)
        {
            var dir = Path.Combine(root, $"{DateTime.Now:yyyyMMdd_HHmmss}_{Environment.ProcessId}{(i > 0 ? "_" + i : "")}");
            if (Directory.Exists(dir)) continue;
            Directory.CreateDirectory(dir);
            var w = new WorkFolder(dir, state ?? new WorkState());
            w.Mine(); w.SaveState();
            return w;
        }
    }

    /// <summary>Dosja kalon te ky proces (hapja e parë ose rikuperimi).</summary>
    public void Mine()
    {
        using var p = Process.GetCurrentProcess();
        State.Pid = p.Id; State.Started = p.StartTime.ToUniversalTime();
    }

    public void SaveState()
    {
        State.At = DateTime.UtcNow;
        SafeFile.Write(Path.Combine(Dir, StateName), JsonSerializer.Serialize(State, VkJson.Options));
    }

    /// <summary>Projekti u mbyll siç duhet: dosja nuk duhet më.</summary>
    public void Delete() { if (Directory.Exists(Dir)) Directory.Delete(Dir, true); }

    // ------------------------------------------------------------------------------------------------ përmbajtja

    /// <summary>Kopjon modelin nga burimi; një burim null nuk preket. Tabelat e vjetra të MIDAS-it zëvendësohen të gjitha.</summary>
    public void SetModel(string? revit, string? midas)
    {
        if (revit is not null) { var to = Path.Combine(Dir, RevitName); System.IO.File.Copy(revit, to + ".tmp", true); System.IO.File.Move(to + ".tmp", to, true); }
        if (midas is not null)
        {
            string to = Path.Combine(Dir, MidasName), next = to + ".ri";
            if (Directory.Exists(next)) Directory.Delete(next, true);
            Directory.CreateDirectory(next);
            // pranë tabelave mund të jenë edhe ndryshimet e projektit (vk_*.json): ato kanë vendin e tyre
            foreach (var f in Directory.EnumerateFiles(midas, "*.json").Where(f => !Path.GetFileName(f).StartsWith("vk_", StringComparison.OrdinalIgnoreCase)))
                System.IO.File.Copy(f, Path.Combine(next, Path.GetFileName(f)));
            if (Directory.Exists(to)) Directory.Delete(to, true);
            Directory.Move(next, to);
        }
        _model = null;
    }

    /// <summary>Kopjon ndryshimet e ruajtura pranë modelit të hapur drejt nga burimi.</summary>
    public void SetEdits(string dir)
    {
        foreach (var n in Side)
        {
            string from = Path.Combine(dir, n), to = Path.Combine(Dir, n);
            if (System.IO.File.Exists(from)) System.IO.File.Copy(from, to, true); else System.IO.File.Delete(to);
        }
    }

    /// <summary>Çfarë hyn te skedari i projektit: emri brenda zip-it dhe skedari.</summary>
    public List<(string Name, string File)> Files()
    {
        var res = new List<(string, string)>();
        if (Revit is { } r) res.Add((RevitName, r));
        if (Midas is { } m) foreach (var f in Directory.EnumerateFiles(m, "*.json").OrderBy(f => f, StringComparer.Ordinal)) res.Add(($"{MidasName}/{Path.GetFileName(f)}", f));
        foreach (var n in Side) if (Path.Combine(Dir, n) is var f && System.IO.File.Exists(f)) res.Add((n, f));
        return res;
    }

    /// <summary>Ku shkon një skedar i zip-it; null = emër i panjohur (injorohet).</summary>
    internal string? Target(string entry)
    {
        if (entry == RevitName || Side.Contains(entry)) return Path.Combine(Dir, entry);
        var p = entry.Split('/');
        return p.Length == 2 && p[0] == MidasName && p[1].EndsWith(".json", StringComparison.OrdinalIgnoreCase) && p[1].IndexOfAny(Bad) < 0 ? Path.Combine(Dir, MidasName, p[1]) : null;
    }
    static readonly char[] Bad = { '/', '\\', ':', '*', '?', '"', '<', '>', '|', '\0' };

    sealed record ModelHash(string Key, string Hash);     // referencë: lexohet nga disa fije njëherësh
    ModelHash? _model;

    /// <summary>
    /// Përmbajtja e projektit si një shenjë e shkurtër: e njëjtë kur asgjë nuk ka ndryshuar. Një skedar ndryshimesh bosh vlen sa mungesa e tij,
    /// prandaj hapja e një dritareje pa ndryshuar gjë nuk e bën projektin "të paruajtur".
    /// </summary>
    public string Stamp()
    {
        var files = Files();
        var model = files.Where(f => !Side.Contains(f.Name)).ToList();
        // modeli mund të jetë dhjetëra MB: lexohet vetëm kur ndryshon
        string key = string.Join("|", model.Select(f => { var i = new FileInfo(f.File); return $"{f.Name}:{i.Length}:{i.LastWriteTimeUtc.Ticks}"; }));
        if (_model is not { } m || m.Key != key)
        {
            var sb = new StringBuilder(State.Demo ?? "");
            foreach (var f in model) { using var s = System.IO.File.OpenRead(f.File); sb.Append(f.Name).Append(Convert.ToHexString(SHA256.HashData(s))); }
            _model = m = new ModelHash(key, Hash(sb.ToString()));
        }
        var ed = new StringBuilder(m.Hash);
        foreach (var f in files.Where(f => Side.Contains(f.Name)))
            if (Meaning(f.File) is { Length: > 0 } t) ed.Append(f.Name).Append(t);
        return Hash(ed.ToString());
    }

    static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..24];

    static string Meaning(string file)
    {
        var text = System.IO.File.ReadAllText(file);
        try { return Prune(JsonNode.Parse(text))?.ToJsonString() ?? ""; }
        catch (JsonException) { return text; }
    }

    static JsonNode? Prune(JsonNode? n)
    {
        switch (n)
        {
            case JsonObject o:
                var r = new JsonObject();
                foreach (var (k, v) in o) if (!k.Equals("schema", StringComparison.OrdinalIgnoreCase) && Prune(v) is { } x) r[k] = x;
                return r.Count == 0 ? null : r;
            case JsonArray a:
                return a.Count == 0 ? null : a.DeepClone();
            default: return n?.DeepClone();
        }
    }

    /// <summary>Projekti ka ndryshime që skedari .vaeku nuk i ka (projekti i hapur drejt nga burimi ruhet vetë pranë tij).</summary>
    public bool Dirty => !State.Linked && Stamp() != State.SavedStamp;

    // ------------------------------------------------------------------------------------------------ rikuperimi

    /// <summary>
    /// Punët që mbetën nga një mbyllje e papritur: dosjet e proceseve që nuk punojnë më dhe kanë diçka të paruajtur. Dosjet pa asgjë për të
    /// shpëtuar hiqen. <paramref name="alive"/> = a punon ende procesi (për testet).
    /// </summary>
    public static List<WorkFolder> Lost(string root, Func<int, DateTime, bool>? alive = null)
    {
        var res = new List<WorkFolder>();
        foreach (var w in All(root))
        {
            if ((alive ?? Alive)(w.State.Pid, w.State.Started)) continue;
            try
            {
                if (w.State.Panel is not null || w.State.Plan is not null || w.Dirty) res.Add(w);
                else w.Delete();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }     // e mban hapur një tjetër: herën tjetër
        }
        return res.OrderByDescending(w => w.State.At).ToList();
    }

    /// <summary>Dosja e një programi tjetër të hapur që punon mbi të njëjtin skedar .vaeku.</summary>
    public static WorkFolder? OpenElsewhere(string root, string file, Func<int, DateTime, bool>? alive = null) =>
        All(root).FirstOrDefault(w => w.State.Pid != Environment.ProcessId && string.Equals(w.State.File, file, StringComparison.OrdinalIgnoreCase) && (alive ?? Alive)(w.State.Pid, w.State.Started));

    static IEnumerable<WorkFolder> All(string root)
    {
        if (!Directory.Exists(root)) yield break;
        foreach (var d in Directory.GetDirectories(root))
        {
            WorkState? s = null;
            try { if (Path.Combine(d, StateName) is var f && System.IO.File.Exists(f)) s = JsonSerializer.Deserialize<WorkState>(System.IO.File.ReadAllText(f), VkJson.Options); }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { }
            if (s is not null) yield return new WorkFolder(d, s);
        }
    }

    static bool Alive(int pid, DateTime started)
    {
        try { using var p = Process.GetProcessById(pid); return Math.Abs((p.StartTime.ToUniversalTime() - started).TotalSeconds) < 5; }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
    }
}
