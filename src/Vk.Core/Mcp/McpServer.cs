using System.Text.Json.Nodes;

namespace Vk.Core.Mcp;

/// <summary>
/// Një program që punon me Claude-in ose ChatGPT-në nëpërmjet urës VkMcp.exe: pluginu në AutoCAD (<see cref="McpCatalog"/>) ose Vaeku
/// Studio (<see cref="StudioCatalog"/>). Secili ka kanalin dhe mjetet e veta.
/// </summary>
/// <param name="Name">Emri te konfigurimi i Claude-it: "vaeku-autocad", "vaeku-studio".</param>
/// <param name="Pipe">Kanali lokal (named pipe), vetëm për përdoruesin aktual.</param>
/// <param name="Title">Emri i programit për mesazhet.</param>
public sealed record McpServer(string Name, string Pipe, string Title, string Instructions, IReadOnlyList<McpCatalog.Tool> Tools)
{
    public JsonArray ToolsJson() => new(Tools.Select(t => (JsonNode)new JsonObject
    {
        ["name"] = t.Name,
        ["description"] = t.Description,
        ["inputSchema"] = t.Schema.DeepClone(),
        ["annotations"] = new JsonObject { ["readOnlyHint"] = t.ReadOnly },
    }).ToArray());
}
