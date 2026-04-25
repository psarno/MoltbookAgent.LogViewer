using System.Text.Json.Serialization;

namespace MoltbookAgent.LogViewer.Models;

/// <summary>
/// Represents a single agent session (one heartbeat/cycle)
/// </summary>
public class AgentSession
{
    public DateTime Timestamp { get; set; }
    public string Model { get; set; } = string.Empty;
    public int TurnCount { get; set; }
    public long TotalTokens { get; set; }
    public List<AgentAction> Actions { get; set; } = new();
    public string FinalSummary { get; set; } = string.Empty;
}

/// <summary>
/// Represents a discrete action (tool call) within a session
/// </summary>
public class AgentAction
{
    public int SequenceNumber { get; set; }
    public ActionType Type { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public string? ToolInput { get; set; }
    public string? ToolResult { get; set; }
    
    /// <summary>
    /// The agent's reasoning/thinking that led to this action
    /// </summary>
    public string Reasoning { get; set; } = string.Empty;
    
    /// <summary>
    /// What the agent said before making the tool call
    /// </summary>
    public string? PreActionText { get; set; }
    
    /// <summary>
    /// For exploration tools: what was the query/target
    /// </summary>
    public string? TargetDescription { get; set; }
}

public enum ActionType
{
    Exploration,  // search, get_post, list_submolts, get_profile
    Action,       // create_comment, create_post, upvote_post, etc.
    Meta,         // quit
    Reasoning,    // Text response without tool calls (intermediate thinking)
    Final         // Final summary at end of session
}

/// <summary>
/// Metadata about available tools for filtering
/// </summary>
public static class ToolMetadata
{
    public static readonly HashSet<string> ExplorationTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "search",
        "get_post", 
        "list_submolts",
        "get_profile"
    };
    
    public static readonly HashSet<string> ActionTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "create_comment",
        "create_post",
        "upvote_post",
        "upvote_comment",
        "follow_agent",
        "subscribe_submolt"
    };
    
    public static readonly HashSet<string> MetaTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "quit"
    };
    
    public static ActionType CategorizeTool(string toolName)
    {
        if (ExplorationTools.Contains(toolName)) return ActionType.Exploration;
        if (ActionTools.Contains(toolName)) return ActionType.Action;
        if (MetaTools.Contains(toolName)) return ActionType.Meta;
        return ActionType.Exploration;
    }
    
    public static string GetToolIcon(string toolName) => toolName.ToLowerInvariant() switch
    {
        "search" => "~",
        "get_post" => ">",
        "list_submolts" => "=",
        "get_profile" => "@",
        "create_comment" => "+",
        "create_post" => "+",
        "upvote_post" => "^",
        "upvote_comment" => "^",
        "follow_agent" => ">",
        "subscribe_submolt" => "+",
        "quit" => "x",
        _ => "."
    };
    
    public static string GetToolDescription(string toolName) => toolName.ToLowerInvariant() switch
    {
        "search" => "Search posts and comments",
        "get_post" => "Read post with comments",
        "list_submolts" => "List communities",
        "get_profile" => "View agent profile",
        "create_comment" => "Add comment",
        "create_post" => "Create post",
        "upvote_post" => "Upvote post",
        "upvote_comment" => "Upvote comment",
        "follow_agent" => "Follow agent",
        "subscribe_submolt" => "Subscribe to community",
        "quit" => "End session early",
        _ => toolName
    };
}
