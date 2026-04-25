using MoltbookAgent.LogViewer.Models;
using Tomlyn;
using Tomlyn.Model;

namespace MoltbookAgent.LogViewer.Services;

public class MemoryParser
{
    public List<Memory> LoadMemories(string memoriesPath)
    {
        try
        {
            if (!File.Exists(memoriesPath))
                return new List<Memory>();

            var toml = File.ReadAllText(memoriesPath);
            return ParseMemoriesFromTOML(toml);
        }
        catch
        {
            return new List<Memory>();
        }
    }

    private List<Memory> ParseMemoriesFromTOML(string tomlContent)
    {
        var memories = new List<Memory>();

        var model = Toml.ToModel(tomlContent);
        if (!model.TryGetValue("memories", out var raw) || raw is not TomlTableArray array)
            return memories;

        foreach (TomlTable table in array)
        {
            var content = table.TryGetValue("content", out var c) ? c?.ToString() : null;
            if (string.IsNullOrEmpty(content)) continue;

            memories.Add(new Memory
            {
                Id       = table.TryGetValue("id",         out var id) ? id?.ToString() ?? Guid.NewGuid().ToString() : Guid.NewGuid().ToString(),
                Content  = content,
                CreatedAt = table.TryGetValue("created_at", out var ca) ? ca?.ToString() ?? DateTime.UtcNow.ToString("O") : DateTime.UtcNow.ToString("O"),
                Priority = table.TryGetValue("priority",   out var p)  ? p?.ToString()  ?? "normal" : "normal",
            });
        }

        return memories;
    }

    public List<string> FormatMemoriesForDisplay(List<Memory> memories)
    {
        return memories.Select((memory, index) =>
        {
            var date = memory.GetCreatedAtTime()?.ToString("MM/dd HH:mm") ?? "Unknown";
            var priority = memory.Priority.ToUpper();
            var preview = memory.Content.Length > 60
                ? memory.Content[..60] + "..."
                : memory.Content;

            return $"{index + 1}. [{priority}] {date}\n   {preview}";
        }).ToList();
    }
}
