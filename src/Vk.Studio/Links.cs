using System.IO;
using Vk.Core.Mcp;
using Vk.Core.Sources;

namespace Vk.Studio;

/// <summary>
/// Lidhjet e VAEKU struct pa dritare: MIDAS (API), Revit (serveri MCP i përdoruesit), Claude dhe ChatGPT (ura VkMcp.exe). E njëjta punë
/// nga dritarja "Lidhjet", nga Ballina dhe nga mjetet e Claude-it.
/// </summary>
static class Links
{
    // ================================================================= MIDAS

    /// <summary>Tabelat nga MIDAS-i i hapur te dosja raw; gabim i qartë kur modeli nuk është i hapur ose çelësi nuk pranohet.</summary>
    public static async Task<List<string>> PullMidas(string raw)
    {
        List<string> t;
        try { t = await Task.Run(() => MidasLink.PullAsync(raw)); }
        catch (MidasSource.RefusedException) { throw; }
        catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or TaskCanceledException)
        { throw new InvalidOperationException("Serveri i MIDAS-it nuk arrihet: " + ex.GetBaseException().Message + ". Kontrollo internetin dhe që MIDAS-i është i hapur e i lidhur (Apps → API Settings → Connect)."); }
        if (!t.Contains("NODE") || !t.Contains("ELEM")) throw new InvalidOperationException($"MIDAS nuk dha nyjet dhe elementet (u morën: {string.Join(", ", t)}). A është modeli i hapur?");
        return t;
    }

    /// <summary>Dosja e tabelave të marra nga MIDAS-i; jo ajo e punës, që humbet kur mbyllet projekti.</summary>
    public static string Raw => (Session.Working ? null : Session.MidasRaw) ?? VkSettings.Load().MidasRaw ?? VkSettings.DefaultRaw;

    // ================================================================= Revit

    /// <summary>Ku lexohen serverët MCP që përdoruesi ka te Claude: Claude Desktop dhe Claude Code.</summary>
    static IEnumerable<string> ConfigFiles() =>
        McpConfig.ClaudeFiles().Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude.json"));

    /// <summary>Serverët që mund të jenë të Revit-it, pa urat tona.</summary>
    public static List<McpEntry> RevitServers()
    {
        var all = ConfigFiles().SelectMany(McpConfig.Entries).Where(e => e.Name is not (McpCatalog.ServerName or StudioCatalog.ServerName)).ToList();
        return RevitMcp.Guess(all).Concat(all).GroupBy(e => (e.Name, e.Command, string.Join('\n', e.Args))).Select(g => g.First()).ToList();
    }

    /// <summary>Serveri i zgjedhur te "Lidhjet", përndryshe i pari që duket i Revit-it. Null = asnjë.</summary>
    public static McpEntry? RevitServer()
    {
        var all = RevitServers();
        return all.FirstOrDefault(e => e.Name == VkSettings.Load().RevitServer) ?? RevitMcp.Guess(all).FirstOrDefault();
    }

    public const string NoRevit = "Te Claude nuk ka asnjë server MCP të Revit-it. Lidhe më parë Revit-in me Claude Desktop, si zakonisht; VAEKU struct përdor të njëjtin server. " +
                                  "Pa të: te Revit-i, moduli vk_cadexport shkruan vk_cad.json dhe hapet me \"Revit…\".";

    static string RevitDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VAEKU", "Revit");

    /// <summary>
    /// Modeli dhe armimi nga Revit-i i hapur → vk_cad.json. I njëjti dokument si projekti i hapur e përditëson skedarin e tij (i vjetri
    /// mbetet .bak); një dokument tjetër merr dosjen e vet te Dokumentet\VAEKU\Revit.
    /// </summary>
    public static async Task<(bool Ok, string Text, string? Path)> PullRevit()
    {
        if (RevitServer() is not { } e) return (false, NoRevit, null);
        var current = Session.Working ? null : Session.RevitJson;     // te projekti me skedar modeli i ri hyn me "Përditëso", jo mbi kopjen e punës
        var (res, path) = await Task.Run(() => RevitMcp.ExportAsync(e, RevitDir, tmp => RevitMcp.Place(tmp, current, RevitDir), TimeSpan.FromMinutes(20)));
        VkLog.Write("REVIT", null, res.Text);
        return (res.Ok, res.Ok ? res.Text : "Revit: " + res.Text, path);
    }

    // ================================================================= Claude dhe ChatGPT

    static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    /// <summary>Ura që nis Claude: kopja e qëndrueshme, jashtë dosjes së programit.</summary>
    public static string Bridge => Path.Combine(Local, "VAEKU", "Claude", "VkMcp.exe");
    /// <summary>Ura e ardhur me këtë version të programit; null = mungon (p.sh. Studio brenda bundle-it të AutoCAD-it).</summary>
    static string? Shipped => new[] { Path.Combine(AppContext.BaseDirectory, "Claude", "VkMcp.exe") }.FirstOrDefault(File.Exists);
    static string Exe => Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "VaekuStudio.exe");
    static string[] BridgeArgs => new[] { "--studio", Exe };

    public enum Client { Claude, ChatGpt }

    /// <summary>Skedarët e konfigurimit të programit; bosh = nuk është instaluar (ose nuk është hapur kurrë).</summary>
    public static List<string> Files(Client c)
    {
        if (c == Client.Claude) return McpConfig.ClaudeFiles();
        var f = McpConfig.CodexFile();
        return Directory.Exists(Path.GetDirectoryName(f)) ? new List<string> { f } : new List<string>();
    }

    public static bool Registered(Client c) => File.Exists(Bridge) && Files(c) is { Count: > 0 } f &&
        f.All(x => c == Client.Claude ? McpConfig.Has(x, StudioCatalog.ServerName, Bridge) : McpConfig.HasCodex(x, StudioCatalog.ServerName, Bridge));

    /// <summary>E shton VAEKU struct te programi. Teksti: çfarë u bë dhe çfarë duhet bërë, ose pse nuk u bë.</summary>
    public static (bool Ok, string Text) Connect(Client c)
    {
        var files = Files(c); string name = c == Client.Claude ? "Claude Desktop" : "ChatGPT / Codex";
        if (files.Count == 0)
            return (false, c == Client.Claude ? "Claude Desktop nuk u gjet në këtë kompjuter. Instaloje, hape një herë, pastaj shtyp sërish \"Lidh\"."
                                              : "Nuk u gjet dosja .codex: instalo Codex-in (ose aplikacionin ChatGPT që e përfshin), hape një herë, pastaj shtyp sërish \"Lidh\".");
        if (Shipped is null && !File.Exists(Bridge)) return (false, "Ura VkMcp.exe mungon te ky instalim. Përditëso VAEKU struct nga ikona e instalimit (studio.ps1).");
        try
        {
            if (Shipped is { } s) BridgeFile.Refresh(s, Bridge);
            bool changed = false;
            foreach (var f in files) changed |= c == Client.Claude ? McpConfig.Register(f, StudioCatalog.ServerName, Bridge, BridgeArgs) : McpConfig.RegisterCodex(f, StudioCatalog.ServerName, Bridge, BridgeArgs);
            VkLog.Write("LIDHJET", null, $"{name}: {(changed ? "u shtua" : "ishte")} te {string.Join("; ", files)}");
            return (true, $"VAEKU struct u shtua te {name}. Tani mbylle {name} plotësisht (edhe nga ikona pranë orës) dhe hape sërish: drita bëhet jeshile.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            VkLog.Write("LIDHJET", ex);
            return (false, ex.Message);
        }
    }

    public static (bool Ok, string Text) Disconnect(Client c)
    {
        string name = c == Client.Claude ? "Claude Desktop" : "ChatGPT / Codex";
        try
        {
            foreach (var f in Files(c)) _ = c == Client.Claude ? McpConfig.Remove(f, StudioCatalog.ServerName) : McpConfig.RemoveCodex(f, StudioCatalog.ServerName);
            return (true, $"VAEKU struct u hoq nga {name}. Lidhja pushon kur ta mbyllësh dhe ta hapësh sërish.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { return (false, ex.Message); }
    }

    /// <summary>
    /// Në nisje: kur programi është përditësuar, përditësohet edhe ura, dhe rruga e programit te lidhjet që përdoruesi i ka bërë vetë.
    /// Asgjë nuk shtohet pa e kërkuar ai.
    /// </summary>
    public static void RefreshAtStart()
    {
        try
        {
            if (!File.Exists(Bridge) || Shipped is not { } s) return;
            if (BridgeFile.Refresh(s, Bridge)) VkLog.Write("LIDHJET", null, "ura u përditësua");
            foreach (var c in new[] { Client.Claude, Client.ChatGpt })
                if (Registered(c)) Connect(c);
        }
        catch (Exception ex) { VkLog.Write("LIDHJET", ex); }
    }
}
