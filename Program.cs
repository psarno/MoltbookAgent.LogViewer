using System.Collections.ObjectModel;
using Terminal.Gui;
using Terminal.Gui.App;
using Terminal.Gui.Input;
using Terminal.Gui.Views;
using Terminal.Gui.ViewBase;
using MoltbookAgent.LogViewer.Models;
using MoltbookAgent.LogViewer.Services;
using MoltbookAgent.LogViewer.UI;

namespace MoltbookAgent.LogViewer;

class Program
{
private static LogParser _parser = new();
    private static MemoryParser _memoryParser = new();
    private static List<FileInfo> _logFiles = new();
    private static List<AgentSession> _sessions = new();
    private static List<MoltbookAgent.LogViewer.Models.Memory> _memories = new();
    private const string DefaultLogsDirectory = "logs";
    private const string DefaultMemoriesDirectory = ".";

    private static string _logsDirectory = "";
    private static string _memoriesDirectory = "";
    
    // Filter state
    private static string _searchFilter = "";
    private static ActionType? _typeFilter = null;
    private static string? _toolFilter = null;
    
// UI Components
    private static ListView? _fileListView;
    private static ListView? _sessionListView;
    private static ListView? _actionListView;
    private static FrameView? _detailFrame;
    private static FrameView? _memoryFrame;
    private static ListView? _memoryListView;
    private static Label? _statusLabel;
    private static Label? _actionTypeLabel;
    
    // Detail view components (we manage these manually)
    private static MarkdownView? _detailContentView;
    
    // Currently selected
    private static AgentSession? _selectedSession;
    private static List<AgentAction> _filteredActions = new();
    private static int _selectedActionIndex = -1;

    static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--help")
        {
            Console.WriteLine("MoltbookAgent Log Viewer");
            Console.WriteLine();
            Console.WriteLine("Usage:");
            Console.WriteLine("  MoltbookAgent.LogViewer                        Launch TUI with default logs directory");
            Console.WriteLine("  MoltbookAgent.LogViewer <logsDir>              Launch TUI with specified logs directory");
            Console.WriteLine("  MoltbookAgent.LogViewer --summary               Print agent-readable summary of latest log");
            Console.WriteLine("  MoltbookAgent.LogViewer --summary <file>        Print agent-readable summary of specific file");
            Console.WriteLine("  MoltbookAgent.LogViewer --summary <logsDir>     Print agent-readable summary of latest in directory");
            Console.WriteLine("  MoltbookAgent.LogViewer --help                 Show this help");
            Console.WriteLine();
            Console.WriteLine("TUI Keys: Esc=Quit  Tab=Navigate  Enter=Select  Ctrl+C=Copy");
            Console.WriteLine("TUI Icons: [E]xploration  [A]ction  [M]eta  [T]hinking  [F]inal");
            return;
        }

        if (args.Length > 0 && args[0] == "--summary")
        {
            RunSummaryMode(args.Length > 1 ? args[1] : null);
            return;
        }

_logsDirectory = args.Length > 0
            ? args[0]
            : DefaultLogsDirectory;

        _memoriesDirectory = DefaultMemoriesDirectory;

        Application.Init();
        
        // Create menu
        var menu = new MenuBarv2
        {
            Menus = new MenuBarItemv2[]
            {
                new MenuBarItemv2("_File", new MenuItemv2[]
                {
                    new MenuItemv2("_Open Directory", "", OpenDirectory),
                    new MenuItemv2("_Refresh", "", RefreshFiles),
                    new MenuItemv2("_Quit", "", () => Application.RequestStop())
                }),
                new MenuBarItemv2("_View", new MenuItemv2[]
                {
                    new MenuItemv2("_Search Actions", "", ShowSearchDialog),
                    new MenuItemv2("Filter by _Type", "", ShowTypeFilter),
                    new MenuItemv2("_Clear Filters", "", ClearFilters),
                    new MenuItemv2("_Copy Action Details", "", CopyActionDetails)
                }),
                new MenuBarItemv2("_Help", new MenuItemv2[]
                {
                    new MenuItemv2("_About", "", ShowAbout)
                })
            }
};
        
// Main window
        var mainWindow = new Window
        {
            Title = "MoltbookAgent Log Viewer",
            X = 0,
            Y = 1,
            Width = Dim.Fill(),
            Height = Dim.Fill(1)
        };
        
        // Top container for the 4 side-by-side panels (fills all but last 12 lines)
        var topContainer = new View
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(12) // Leave 12 lines for memory panel
        };
         
        // Panel 1: File list (leftmost, 20%)
        var fileFrame = new FrameView
        {
            Title = "Log Files",
            X = 0,
            Y = 0,
            Width = Dim.Percent(20),
            Height = Dim.Fill()
        };
        
        _fileListView = new ListView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill()
        };
        _fileListView.OpenSelectedItem += (s, e) => _sessionListView?.SetFocus();
        _fileListView.SelectedItemChanged += (s, e) => OnFileSelectionChanged();
        fileFrame.Add(_fileListView);
        
        // Panel 2: Session list (20%)
        var sessionFrame = new FrameView
        {
            Title = "Sessions",
            X = Pos.Right(fileFrame),
            Y = 0,
            Width = Dim.Percent(20),
            Height = Dim.Fill()
        };
        
        _sessionListView = new ListView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill()
        };
        _sessionListView.SelectedItemChanged += (s, e) => OnSessionSelected();
        _sessionListView.OpenSelectedItem += (s, e) => FocusActionList();
        sessionFrame.Add(_sessionListView);
        
        // Panel 3: Action list (25%)
        var actionFrame = new FrameView
        {
            Title = "Actions",
            X = Pos.Right(sessionFrame),
            Y = 0,
            Width = Dim.Percent(25),
            Height = Dim.Fill()
        };
        
        _actionListView = new ListView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill()
        };
        _actionListView.SelectedItemChanged += (s, e) => OnActionSelected();
        actionFrame.Add(_actionListView);
        
        // Panel 4: Detail view (remaining space)
        _detailFrame = new FrameView
        {
            Title = "Action Details",
            X = Pos.Right(actionFrame),
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill()
        };
        
        // Detail header (tool name, type, etc.)
        _actionTypeLabel = new Label
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = 1,
            TextAlignment = Alignment.Start
        };
        
        // Detail content - use MarkdownView but keep content small
        _detailContentView = new MarkdownView
        {
            X = 0,
            Y = 1,
            Width = Dim.Fill(),
            Height = Dim.Fill(1),
        };
        
        _detailFrame.Add(_actionTypeLabel, _detailContentView);
        
        // Add top panels to container
        topContainer.Add(fileFrame, sessionFrame, actionFrame, _detailFrame);
        
        // Memory panel (full width, at bottom with fixed height)
        _memoryFrame = new FrameView
        {
            Title = "Memories",
            X = 0,
            Y = Pos.Bottom(topContainer), // Position below top container
            Width = Dim.Fill(),
            Height = 12 // Fixed height of 12 lines
        };
        
        _memoryListView = new ListView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(1)
        };
        _memoryListView.SelectedItemChanged += (s, e) => OnMemorySelected();
        _memoryFrame.Add(_memoryListView);
        
        // Add containers to main window
        mainWindow.Add(topContainer, _memoryFrame);
        
        // Status bar
        _statusLabel = new Label
        {
            Text = " Ready",
            X = 0,
            Y = Pos.Bottom(mainWindow),
            Width = Dim.Fill(),
            Height = 1
        };
        
        var topLevel = new Toplevel();
        topLevel.Add(menu);
        topLevel.Add(mainWindow);
        topLevel.Add(_statusLabel);
        
// Load initial data
        LoadLogFiles();
        LoadMemories();
        
        // Keyboard shortcuts
        Application.QuitKey = Key.Esc;
        
        Application.Run(topLevel);
        topLevel.Dispose();
        Application.Shutdown();
    }
    
    private static void LoadLogFiles()
    {
        _logFiles.Clear();
        
        if (Directory.Exists(_logsDirectory))
        {
            var files = Directory.GetFiles(_logsDirectory, "*.jsonl")
                .Select(f => new FileInfo(f))
                .OrderByDescending(f => f.LastWriteTime);
            _logFiles.AddRange(files);
        }
        
        var fileNames = _logFiles.Select(f =>
        {
            var name = f.Name.Replace(".jsonl", "");
            return $"{name}  {f.Length / 1024}KB";
        }).ToList();
        
        _fileListView?.SetSource(new ObservableCollection<string>(fileNames));
        UpdateStatus();
    }
    
    private static void OnFileSelectionChanged()
    {
        var index = _fileListView?.SelectedItem ?? -1;
        if (index < 0 || index >= _logFiles.Count) return;
        LoadSessions(_logFiles[index].FullName);
    }
    
    private static void LoadSessions(string filePath)
    {
        _sessions = _parser.ParseLogFile(filePath);
        ApplySessionFilter();
        UpdateStatus();
    }
    
    private static void ApplySessionFilter()
    {
        var summaries = _sessions.Select((s, i) =>
        {
            var date = s.Timestamp.ToString("MM/dd HH:mm");
            var model = s.Model.Split('/').LastOrDefault()?.Split('-').FirstOrDefault() ?? s.Model;
            return $"{i + 1}. {date} {model} {s.TotalTokens:N0}tok {s.Actions.Count}act";
        }).ToList();
        
        _sessionListView?.SetSource(new ObservableCollection<string>(summaries));
        
        if (_detailFrame != null)
        {
            _detailFrame.Title = $"Sessions ({_sessions.Count})";
        }
        
        // Clear action list
        _actionListView?.SetSource(new ObservableCollection<string>());
        ClearDetailView();
    }
    
    private static void OnSessionSelected()
    {
        var index = _sessionListView?.SelectedItem ?? -1;
        if (index < 0 || index >= _sessions.Count)
        {
            _selectedSession = null;
            _filteredActions.Clear();
            _actionListView?.SetSource(new ObservableCollection<string>());
            ClearDetailView();
            return;
        }
        
        _selectedSession = _sessions[index];
        ApplyActionFilter();
    }
    
    private static void ApplyActionFilter()
    {
        if (_selectedSession == null) return;
        
        _filteredActions = _selectedSession.Actions.ToList();
        
        // Apply search filter
        if (!string.IsNullOrWhiteSpace(_searchFilter))
        {
            _filteredActions = _filteredActions.Where(a =>
                a.ToolName.Contains(_searchFilter, StringComparison.OrdinalIgnoreCase) ||
                a.TargetDescription?.Contains(_searchFilter, StringComparison.OrdinalIgnoreCase) == true ||
                a.Reasoning.Contains(_searchFilter, StringComparison.OrdinalIgnoreCase)
            ).ToList();
        }
        
        // Apply type filter
        if (_typeFilter.HasValue)
        {
            _filteredActions = _filteredActions.Where(a => a.Type == _typeFilter.Value).ToList();
        }
        
        // Apply tool filter
        if (!string.IsNullOrEmpty(_toolFilter))
        {
            _filteredActions = _filteredActions.Where(a => 
                a.ToolName.Equals(_toolFilter, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        
        var actionDisplay = _filteredActions.Select((a, i) =>
        {
            var icon = ToolMetadata.GetToolIcon(a.ToolName);
            var typeIndicator = a.Type switch
            {
                ActionType.Exploration => "[E]",
                ActionType.Action => "[A]",
                ActionType.Meta => "[M]",
                ActionType.Reasoning => "[T]",
                ActionType.Final => "[F]",
                _ => "[?]"
            };
            var target = a.TargetDescription ?? ToolMetadata.GetToolDescription(a.ToolName);
            var shortTarget = target.Length > 35 ? target[..35] + "..." : target;
            return $"{i + 1}. {typeIndicator} {icon} {a.ToolName}  {shortTarget}";
        }).ToList();
        
        _actionListView?.SetSource(new ObservableCollection<string>(actionDisplay));
        
        if (_detailFrame != null)
        {
            _detailFrame.Title = $"Actions ({_filteredActions.Count}/{_selectedSession.Actions.Count})";
        }
        
        ClearDetailView();
    }
    
    private static void OnActionSelected()
    {
        var index = _actionListView?.SelectedItem ?? -1;
        _selectedActionIndex = index;
        
        if (index < 0 || index >= _filteredActions.Count)
        {
            ClearDetailView();
            return;
        }
        
        var action = _filteredActions[index];
        DisplayActionDetails(action);
    }
    
    private static void DisplayActionDetails(AgentAction action)
    {
        if (_actionTypeLabel == null || _detailContentView == null) return;
        
        // Update header
        var icon = ToolMetadata.GetToolIcon(action.ToolName);
        var typeLabel = action.Type switch
        {
            ActionType.Exploration => "Exploration",
            ActionType.Action => "Action",
            ActionType.Meta => "Meta",
            ActionType.Reasoning => "Thinking",
            ActionType.Final => "Final Summary",
            _ => "Unknown"
        };
        
        _actionTypeLabel.Text = $"{icon} {action.ToolName} | {typeLabel} | Step {action.SequenceNumber}";
        
        // Build detail content - keep it focused and limited
        var content = new System.Text.StringBuilder();
        
        if (!string.IsNullOrEmpty(action.TargetDescription))
        {
            content.AppendLine($"Target: {action.TargetDescription}");
            content.AppendLine(new string('-', 40));
        }
        
        if (action.Type == ActionType.Reasoning || action.Type == ActionType.Final)
        {
            content.AppendLine("Reasoning:");
            content.AppendLine(action.Reasoning);
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(action.Reasoning))
            {
                content.AppendLine("Agent's Thinking:");
                content.AppendLine(action.Reasoning);
                content.AppendLine();
            }
            
            if (!string.IsNullOrEmpty(action.ToolInput))
            {
                content.AppendLine("Input:");
                content.AppendLine(action.ToolInput);
                content.AppendLine();
            }
            
            if (!string.IsNullOrEmpty(action.ToolResult))
            {
                content.AppendLine("Result:");
                // Truncate very long results
                var result = action.ToolResult;
                if (result.Length > 10000)
                {
                    content.AppendLine(result[..5000]);
                    content.AppendLine();
                    content.AppendLine($"... [{result.Length - 10000} characters truncated] ...");
                    content.AppendLine();
                    content.AppendLine(result[^5000..]);
                }
                else
                {
                    content.AppendLine(result);
                }
            }
        }
        
        // Keep content reasonable size - MarkdownView handles markdown formatting
        var text = content.ToString();
        if (text.Length > 20000)
        {
            text = text[..10000] + $"\n\n... [{text.Length - 20000} characters truncated] ...\n\n" + text[^10000..];
        }
        
        _detailContentView.SetMarkdown(text);
    }
    
    private static void ClearDetailView()
    {
        if (_actionTypeLabel != null) _actionTypeLabel.Text = "";
        if (_detailContentView != null) _detailContentView.Clear();
    }
    
private static void FocusActionList()
    {
        _actionListView?.SetFocus();
    }
    
    private static void OnMemorySelected()
    {
        // Handle memory selection if needed
        // For now, just display the full memory content in the detail view
        var index = _memoryListView?.SelectedItem ?? -1;
        if (index < 0 || index >= _memories.Count)
        {
            ClearDetailView();
            return;
        }
        
        var memory = _memories[index];
        DisplayMemoryDetails(memory);
    }
    
    private static void DisplayMemoryDetails(MoltbookAgent.LogViewer.Models.Memory memory)
    {
        if (_actionTypeLabel == null || _detailContentView == null) return;
        
        // Update header for memory
        _actionTypeLabel.Text = $"🧠 Memory | {memory.Priority.ToUpper()} Priority | {memory.GetCreatedAtTime()?.ToString("MM/dd HH:mm") ?? "Unknown"}";
        
        // Format memory content for display
        var content = new System.Text.StringBuilder();
        content.AppendLine(memory.Content);
        
        // Add metadata
        if (!string.IsNullOrEmpty(memory.Id))
        {
            content.AppendLine();
            content.AppendLine($"ID: {memory.Id}");
        }
        
        var text = content.ToString();
        _detailContentView.SetMarkdown(text);
    }
    
    private static void ShowSearchDialog()
    {
        using var dialog = new Dialog
        {
            Title = "Search Actions",
            Width = 60,
            Height = 12
        };
        
        var label = new Label
        {
            Text = "Filter:",
            X = 1,
            Y = 1
        };
        
        var input = new TextField
        {
            Text = _searchFilter,
            X = 10,
            Y = 1,
            Width = 40
        };
        
        var hintLabel = new Label
        {
            Text = "Searches: tool name, target, reasoning",
            X = 1,
            Y = 3
        };
        
        var okBtn = new Button
        {
            Text = "OK",
            X = 15,
            Y = 6
        };
        okBtn.Accepting += (s, e) =>
        {
            _searchFilter = input.Text?.ToString() ?? "";
            ApplyActionFilter();
            Application.RequestStop();
        };
        
        var cancelBtn = new Button
        {
            Text = "Cancel",
            X = 30,
            Y = 6
        };
        cancelBtn.Accepting += (s, e) => Application.RequestStop();
        
        dialog.Add(label, input, hintLabel, okBtn, cancelBtn);
        Application.Run(dialog);
    }
    
    private static void ShowTypeFilter()
    {
        using var dialog = new Dialog
        {
            Title = "Filter by Action Type",
            Width = 50,
            Height = 14
        };
        
        var types = new[]
        {
            ("All", (ActionType?)null),
            ("Exploration (search, get_post, etc.)", ActionType.Exploration),
            ("Actions (create, upvote, follow)", ActionType.Action),
            ("Reasoning (thinking)", ActionType.Reasoning),
            ("Final Summary", ActionType.Final)
        };
        
        var listView = new ListView
        {
            X = 1,
            Y = 1,
            Width = Dim.Fill(2),
            Height = Dim.Fill(3)
        };
        listView.SetSource(new ObservableCollection<string>(types.Select(t => t.Item1).ToList()));
        
        var okBtn = new Button
        {
            Text = "OK",
            X = 10,
            Y = Pos.Bottom(dialog) - 3
        };
        okBtn.Accepting += (s, e) =>
        {
            var idx = listView.SelectedItem;
            if (idx >= 0 && idx < types.Length)
            {
                _typeFilter = types[idx].Item2;
                ApplyActionFilter();
            }
            Application.RequestStop();
        };
        
        var cancelBtn = new Button
        {
            Text = "Cancel",
            X = 25,
            Y = Pos.Bottom(dialog) - 3
        };
        cancelBtn.Accepting += (s, e) => Application.RequestStop();
        
        dialog.Add(listView, okBtn, cancelBtn);
        Application.Run(dialog);
    }
    
    private static void ClearFilters()
    {
        _searchFilter = "";
        _typeFilter = null;
        _toolFilter = null;
        ApplyActionFilter();
    }
    
    private static void CopyActionDetails()
    {
        if (_selectedActionIndex < 0 || _selectedActionIndex >= _filteredActions.Count) return;
        
        var action = _filteredActions[_selectedActionIndex];
        var content = (_detailContentView?.GetText() ?? "");
        
        try
        {
            TextCopy.ClipboardService.SetText(content);
            UpdateStatus("Copied to clipboard");
        }
        catch
        {
            UpdateStatus("Failed to copy");
        }
    }
    
    private static void OpenDirectory()
    {
        using var dialog = new Dialog
        {
            Title = "Open Logs Directory",
            Width = 60,
            Height = 10
        };
        
        var label = new Label
        {
            Text = "Path:",
            X = 1,
            Y = 1
        };
        
        var input = new TextField
        {
            Text = _logsDirectory,
            X = 10,
            Y = 1,
            Width = 40
        };
        
        var okBtn = new Button
        {
            Text = "OK",
            X = 15,
            Y = 4
        };
        okBtn.Accepting += (s, e) =>
        {
            _logsDirectory = input.Text?.ToString() ?? _logsDirectory;
            LoadLogFiles();
            Application.RequestStop();
        };
        
        var cancelBtn = new Button
        {
            Text = "Cancel",
            X = 30,
            Y = 4
        };
        cancelBtn.Accepting += (s, e) => Application.RequestStop();
        
        dialog.Add(label, input, okBtn, cancelBtn);
        Application.Run(dialog);
    }
    
    private static void RefreshFiles()
    {
        LoadLogFiles();
        _sessions.Clear();
        _filteredActions.Clear();
        _sessionListView?.SetSource(new ObservableCollection<string>());
        _actionListView?.SetSource(new ObservableCollection<string>());
        ClearDetailView();
    }
    
    private static void ShowAbout()
    {
        MessageBox.Query("About", 
            "MoltbookAgent Log Viewer v2\n\n" +
            "Action-based log browser for agent sessions\n" +
            "Built with Terminal.Gui v2\n\n" +
            "Icons: [E]xploration [A]ction [M]eta [T]hinking [F]inal\n" +
            "Keyboard: Esc=Quit, Tab=Navigate, Enter=Select",
            "OK");
    }
    
private static void LoadMemories()
    {
        var memoriesPath = Path.Combine(_memoriesDirectory, "memories.toml");
        _memories = _memoryParser.LoadMemories(memoriesPath);
        
        var formattedMemories = _memoryParser.FormatMemoriesForDisplay(_memories);
        _memoryListView?.SetSource(new ObservableCollection<string>(formattedMemories));
        
        if (_memoryFrame != null)
        {
            _memoryFrame.Title = $"Memories ({_memories.Count})";
        }
    }
    
    private static void UpdateStatus(string? message = null)
    {
        if (_statusLabel == null) return;

        if (message != null)
        {
            _statusLabel.Text = $" {message}";
        }
        else
        {
            _statusLabel.Text = $" Files: {_logFiles.Count} | Sessions: {_sessions.Count} | Actions: {_filteredActions.Count} | Memories: {_memories.Count} | Dir: {_logsDirectory}";
        }
    }

    // -------------------------------------------------------------------------
    // --summary mode: condensed markdown output for agents to read
    // -------------------------------------------------------------------------

    private static void RunSummaryMode(string? arg)
    {
        var defaultLogsDir = DefaultLogsDirectory;
        string? filePath = null;

        if (arg != null)
        {
            if (File.Exists(arg))
            {
                filePath = arg;
            }
            else if (Directory.Exists(arg))
            {
                filePath = LatestLogIn(arg);
            }
            else
            {
                Console.Error.WriteLine($"Path not found: {arg}");
                return;
            }
        }
        else
        {
            filePath = LatestLogIn(defaultLogsDir);
        }

        if (filePath == null)
        {
            Console.Error.WriteLine($"No .jsonl log files found in: {defaultLogsDir}");
            return;
        }

        var parser = new LogParser();
        var sessions = parser.ParseLogFile(filePath);
        var fileInfo = new FileInfo(filePath);

        Console.WriteLine($"# Log: {fileInfo.Name}  ({fileInfo.Length / 1024} KB)");
        Console.WriteLine($"# Sessions: {sessions.Count}");
        Console.WriteLine();

        foreach (var (session, si) in sessions.Select((s, i) => (s, i + 1)))
        {
            Console.WriteLine($"## Session {si}: {session.Timestamp:yyyy-MM-dd HH:mm} | {session.Model} | {session.TotalTokens:N0} tokens | {session.Actions.Count} steps");
            Console.WriteLine();

            foreach (var action in session.Actions)
            {
                if (action.Type == ActionType.Final)
                {
                    Console.WriteLine("### Final Summary");
                    Console.WriteLine(Truncate(action.Reasoning, 1000));
                    Console.WriteLine();
                    continue;
                }

                if (action.Type == ActionType.Reasoning)
                {
                    Console.WriteLine($"[{action.SequenceNumber}] (thinking)");
                    if (!string.IsNullOrWhiteSpace(action.Reasoning))
                        Console.WriteLine($"    {Truncate(action.Reasoning, 250)}");
                    Console.WriteLine();
                    continue;
                }

                // Tool call line
                var target = action.TargetDescription ?? ToolMetadata.GetToolDescription(action.ToolName);
                Console.WriteLine($"[{action.SequenceNumber}] {action.ToolName} → {target}");

                // Reasoning/pre-action text
                if (!string.IsNullOrWhiteSpace(action.PreActionText))
                    Console.WriteLine($"    > {Truncate(action.PreActionText, 250)}");

                // For write actions show the actual content sent
                if (action.Type == ActionType.Action && !string.IsNullOrEmpty(action.ToolInput))
                {
                    var content = ExtractJsonField(action.ToolInput, "content", "body", "title");
                    if (content != null)
                        Console.WriteLine($"    Content: \"{Truncate(content, 400)}\"");
                }

                // Result summary
                if (!string.IsNullOrEmpty(action.ToolResult))
                {
                    var summary = SummarizeToolResult(action.ToolName, action.ToolResult);
                    if (summary != null)
                        Console.WriteLine($"    Result: {summary}");
                }

                Console.WriteLine();
            }

            if (si < sessions.Count)
            {
                Console.WriteLine(new string('-', 60));
                Console.WriteLine();
            }
        }
    }

    private static string? LatestLogIn(string dir) =>
        Directory.Exists(dir)
            ? Directory.GetFiles(dir, "*.jsonl")
                .OrderByDescending(f => new FileInfo(f).LastWriteTime)
                .FirstOrDefault()
            : null;

    private static string Truncate(string text, int max)
    {
        text = text.Trim().ReplaceLineEndings(" ");
        return text.Length <= max ? text : text[..max] + "…";
    }

    private static string? ExtractJsonField(string json, params string[] fieldNames)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            foreach (var name in fieldNames)
            {
                if (doc.RootElement.TryGetProperty(name, out var val))
                {
                    var s = val.GetString();
                    if (!string.IsNullOrEmpty(s)) return s;
                }
            }
        }
        catch { }
        return null;
    }

    private static string? SummarizeToolResult(string toolName, string result)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(result);
            var root = doc.RootElement;

            if (root.TryGetProperty("success", out var success) && !success.GetBoolean())
            {
                var err = root.TryGetProperty("error", out var e) ? e.GetString() : "failed";
                return $"FAILED: {err}";
            }

            return toolName.ToLowerInvariant() switch
            {
                "search"           => root.TryGetProperty("count", out var c) ? $"{c.GetInt32()} results" : null,
                "get_post"         => root.TryGetProperty("comment_count", out var cc) ? $"{cc.GetInt32()} comments" : null,
                "list_submolts"    => root.TryGetProperty("count", out var sc) ? $"{sc.GetInt32()} communities" : null,
                "get_profile"      => root.TryGetProperty("agent", out var ag) && ag.TryGetProperty("karma", out var k)
                                        ? $"karma: {k.GetInt32()}" : null,
                "create_comment"   => "✓ Comment created",
                "create_post"      => "✓ Post created",
                "upvote_post"      => "✓ Upvoted",
                "upvote_comment"   => "✓ Upvoted",
                "follow_agent"     => "✓ Following",
                "subscribe_submolt"=> "✓ Subscribed",
                _                  => null
            };
        }
        catch { }
        return null;
    }
}
