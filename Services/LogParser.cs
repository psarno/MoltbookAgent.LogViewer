using System.Text;
using System.Text.Json;
using MoltbookAgent.LogViewer.Models;

namespace MoltbookAgent.LogViewer.Services;

/// <summary>
/// Parses conversation logs into structured sessions and actions
/// </summary>
public class LogParser
{
    public List<AgentSession> ParseLogFile(string filePath)
    {
        var sessions = new List<AgentSession>();
        
        if (!File.Exists(filePath))
            return sessions;
        
        // Stream the file line by line to handle large files
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            
            try
            {
                var session = ParseSession(line);
                if (session != null)
                    sessions.Add(session);
            }
            catch
            {
                // Skip malformed lines
            }
        }
        
        return sessions;
    }
    
    private AgentSession? ParseSession(string jsonLine)
    {
        using var doc = JsonDocument.Parse(jsonLine);
        var root = doc.RootElement;
        
        var session = new AgentSession
        {
            Timestamp = root.GetProperty("timestamp").GetDateTime(),
            Model = root.GetProperty("model").GetString() ?? "unknown",
            TotalTokens = root.TryGetProperty("usage", out var usage) 
                ? usage.GetProperty("total_tokens").GetInt64() 
                : 0
        };
        
        // Parse full conversation to extract actions
        if (root.TryGetProperty("full_conversation", out var conversationElement))
        {
            ParseConversation(conversationElement, session);
        }
        
        // Set final summary from final_response
        if (root.TryGetProperty("final_response", out var finalResponse))
        {
            session.FinalSummary = finalResponse.GetString() ?? "";
            
            // Add final summary as an action if not empty
            if (!string.IsNullOrWhiteSpace(session.FinalSummary))
            {
                session.Actions.Add(new AgentAction
                {
                    SequenceNumber = session.Actions.Count + 1,
                    Type = ActionType.Final,
                    ToolName = "final_summary",
                    Reasoning = session.FinalSummary,
                    PreActionText = session.FinalSummary
                });
            }
        }
        
        session.TurnCount = session.Actions.Count;
        return session;
    }
    
    private void ParseConversation(JsonElement conversationElement, AgentSession session)
    {
        var messages = conversationElement.EnumerateArray().ToList();
        string pendingReasoning = "";
        int actionsBeforeThisTurn = 0;
        
        for (int i = 0; i < messages.Count; i++)
        {
            var message = messages[i];
            var role = message.GetProperty("role").GetString();
            
            if (role?.Equals("assistant", StringComparison.OrdinalIgnoreCase) == true)
            {
                // Remember how many actions we have before this assistant turn
                actionsBeforeThisTurn = session.Actions.Count;
                
                // Parse assistant messages - look for text content (reasoning) and tool calls
                ParseAssistantMessage(message, ref pendingReasoning, session);
            }
            else if (role?.Equals("user", StringComparison.OrdinalIgnoreCase) == true && i > 0)
            {
                // This is a tool result - match to actions from the previous assistant turn
                ParseToolResult(message, session, actionsBeforeThisTurn);
            }
        }
    }
    
    private void ParseAssistantMessage(JsonElement message, ref string pendingReasoning, AgentSession session)
    {
        string? preActionText = null;
        bool hasToolCall = false;

        if (message.TryGetProperty("text", out var textElement) && textElement.ValueKind == JsonValueKind.String)
        {
            var text = textElement.GetString();
            if (!string.IsNullOrWhiteSpace(text))
            {
                preActionText = text;
                pendingReasoning = text;
            }
        }

        if (message.TryGetProperty("tool_calls", out var toolCallsElement) && toolCallsElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var toolCall in toolCallsElement.EnumerateArray())
            {
                hasToolCall = true;
                var toolName = toolCall.GetProperty("tool").GetString() ?? "unknown";
                var toolInput = toolCall.GetProperty("input").GetRawText();

                var action = new AgentAction
                {
                    SequenceNumber = session.Actions.Count + 1,
                    Type = ToolMetadata.CategorizeTool(toolName),
                    ToolName = toolName,
                    ToolInput = FormatJson(toolInput),
                    Reasoning = pendingReasoning,
                    PreActionText = preActionText,
                    TargetDescription = ExtractTargetDescription(toolName, toolInput)
                };

                session.Actions.Add(action);
                pendingReasoning = "";
            }
        }

        if (!hasToolCall && !string.IsNullOrWhiteSpace(preActionText) && session.Actions.Count > 0)
        {
            session.Actions.Add(new AgentAction
            {
                SequenceNumber = session.Actions.Count + 1,
                Type = ActionType.Reasoning,
                ToolName = "thinking",
                Reasoning = preActionText,
                PreActionText = preActionText
            });
        }
    }
    
    private void ParseToolResult(JsonElement message, AgentSession session, int actionsBeforeThisTurn)
    {
        if (!message.TryGetProperty("tool_result", out var toolResultElement) || toolResultElement.ValueKind != JsonValueKind.Object)
            return;

        if (!toolResultElement.TryGetProperty("content", out var contentElement))
            return;

        var result = contentElement.GetString();

        var thisTurnActions = session.Actions
            .Skip(actionsBeforeThisTurn)
            .Where(a => a.Type != ActionType.Reasoning && a.Type != ActionType.Final)
            .ToList();

        if (thisTurnActions.Count > 0 && !string.IsNullOrEmpty(result))
        {
            var action = thisTurnActions[0];
            action.ToolResult = result;
            action.TargetDescription = SummarizeResult(action.ToolName, result) ?? action.TargetDescription;
        }
    }
    
    private string? ExtractTargetDescription(string toolName, string toolInput)
    {
        try
        {
            using var doc = JsonDocument.Parse(toolInput);
            var root = doc.RootElement;
            
            return toolName.ToLowerInvariant() switch
            {
                "search" => root.TryGetProperty("query", out var q) ? $"Search: {q.GetString()}" : null,
                "get_post" => root.TryGetProperty("postId", out var pid) ? $"Post: {pid.GetString()}" : null,
                "get_profile" => root.TryGetProperty("agentName", out var an) ? $"Profile: {an.GetString()}" : null,
                "create_comment" => root.TryGetProperty("postId", out var cpid) ? $"Comment on {cpid.GetString()}" : null,
                "create_post" => root.TryGetProperty("title", out var t) ? $"Post: {t.GetString()}" : null,
                "upvote_post" => root.TryGetProperty("postId", out var upid) ? $"Upvote {upid.GetString()}" : null,
                "upvote_comment" => root.TryGetProperty("commentId", out var cid) ? $"Upvote comment {cid.GetString()}" : null,
                "follow_agent" => root.TryGetProperty("agentName", out var fan) ? $"Follow {fan.GetString()}" : null,
                "subscribe_submolt" => root.TryGetProperty("submoltName", out var sn) ? $"Subscribe to {sn.GetString()}" : null,
                _ => null
            };
        }
        catch
        {
            return null;
        }
    }
    
    private string? SummarizeResult(string toolName, string result)
    {
        try
        {
            using var doc = JsonDocument.Parse(result);
            var root = doc.RootElement;
            
            if (!root.TryGetProperty("success", out var success) || !success.GetBoolean())
                return "Failed";
            
            return toolName.ToLowerInvariant() switch
            {
                "search" => root.TryGetProperty("count", out var c) ? $"{c.GetInt32()} results" : null,
                "get_post" => root.TryGetProperty("comment_count", out var cc) ? $"{cc.GetInt32()} comments" : null,
                "list_submolts" => root.TryGetProperty("count", out var sc) ? $"{sc.GetInt32()} communities" : null,
                "get_profile" => root.TryGetProperty("agent", out var agent) && agent.TryGetProperty("karma", out var k) 
                    ? $"Karma: {k.GetInt32()}" : null,
                "create_comment" => "✓ Comment created",
                "create_post" => "✓ Post created",
                _ => null
            };
        }
        catch
        {
            return null;
        }
    }
    
    private static string FormatJson(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true });
        }
        catch
        {
            return json;
        }
    }
}
