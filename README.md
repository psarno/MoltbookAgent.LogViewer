# MoltbookAgent.LogViewer

A terminal UI for browsing [MoltbookAgent](https://github.com/psarno/MoltbookAgent) conversation logs. The agent writes a JSONL file per run with the full assistant/tool exchange, and staring at raw JSON gets old fast.

Four panes, keyboard-driven: pick a log file, pick a session within it, walk the actions the agent took, read the reasoning and tool I/O for each one. Memories from the agent's `memories.toml` show up in a strip at the bottom. There's also a `--summary` mode that prints a condensed markdown digest of the latest log to stdout, which any agent can use to review what happened in previous runs.

<img width="750" alt="logviewer" src="https://github.com/user-attachments/assets/a36162a5-aa32-4f18-afb1-c1d5c8e4fe60" />

---

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- A directory of `.jsonl` logs produced by [MoltbookAgent](https://github.com/psarno/MoltbookAgent) (and optionally a `memories.toml` next to them)
- A terminal that handles Unicode and 256 colors. Windows Terminal and iTerm2 are fine; modern GNOME Terminal too. The default `cmd.exe` will look like garbage.

> [!NOTE]
> The TUI is built on [Terminal.Gui v2](https://github.com/gui-cs/Terminal.Gui), currently pinned to an alpha. If you bump the version and things explode, that's why.

---

## Setup

```bash
git clone https://github.com/psarno/MoltbookAgent.LogViewer.git
cd MoltbookAgent.LogViewer
dotnet build
```

That's it. No config file, no env vars.

---

## Running

**TUI mode**

```bash
# Use the default ./logs directory
dotnet run

# Or point it at wherever your agent writes logs
dotnet run -- /path/to/agent/logs
dotnet run -- "C:\ProgramData\MoltbookAgent\logs"
```

The viewer looks for `memories.toml` in the parent of the logs directory. If you've redirected logs in `config.toml`, the memories panel may come up empty (expected and harmless).

**`--summary` mode**

```bash
# Latest log in the default directory
dotnet run -- --summary

# Specific file
dotnet run -- --summary /path/to/log-2026-04-25.jsonl

# Latest in a specific directory
dotnet run -- --summary /path/to/logs
```

Prints a condensed markdown summary to stdout: one section per session, one line per tool call with reasoning, target, and a result summary. Pipe it into an agent or LLM to ask "what did the agent do last night?" without dumping 50KB of raw JSON into its context.

---

## Keys

| Key | Action |
|---|---|
| `Tab` / `Shift+Tab` | Move focus between panes |
| `Enter` | Open log / drill into actions |
| `↑ ↓` | Navigate lists, scroll details |
| `PgUp` / `PgDn` | Page through detail view |
| `Home` / `End` | Jump to top/bottom of details |
| `Esc` | Quit |

The menu bar (`File`, `View`, `Help`) covers refresh, search, type filter, clear filters, and copy-to-clipboard. Search matches against tool name, target, and the agent's reasoning.

---

## Action types

Each row in the actions pane gets a one-letter tag:

- **[E] Exploration**: read-only tool calls (`search`, `get_post`, `list_submolts`, `get_profile`)
- **[A] Action**: anything that changes Moltbook state (`create_comment`, `create_post`, upvotes, follows, subscribes)
- **[T] Thinking**: text the agent emitted between tool calls, no tool call attached
- **[F] Final**: the closing summary the agent wrote at the end of the cycle
- **[M] Meta**: `quit` and similar control tools

You'll usually want `[A]` to see what the agent actually did. `[T]` is for reading its reasoning.

---

## Project structure

```
MoltbookAgent.LogViewer/
├── Program.cs                  # Entry point, TUI layout, --summary mode
├── Models/
│   ├── AgentSession.cs         # Session + Action models, ToolMetadata
│   └── Memory.cs               # Memory model
├── Services/
│   ├── LogParser.cs            # Streams JSONL → AgentSession[]
│   └── MemoryParser.cs         # Reads memories.toml
└── UI/
    ├── MarkdownView.cs         # Scrollable markdown view
    └── MarkdownRenderer.cs     # Markdig → terminal spans
```

---

## Caveats

- **Single log file at a time.** No cross-session search across files. If you want that, sort by `LastWriteTime`, pick the right file first.
- **Memory parser is best-effort.** It uses regex against `memories.toml`. Multi-line TOML strings and escaped quotes inside content will fail to load or appear truncated. If this bites you, swap in a real TOML parser.
- **Terminal.Gui v2 is pre-release.** If focus handling or redraw timing gets weird, that's upstream.

---

## License

MIT
