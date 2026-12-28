# Live Status Tray

A small Windows app that shows in the system tray whether Claude Code, Gemini or Hermes Agent is at work, also while the
plugin's panel is closed. It is separate from the plugin: installing the plugin does not install it.

| Icon | Meaning |
|---|---|
| turning arc | at least one tool is working |
| yellow, `!` | a tool needs you |
| red cross | a tool stopped with an error in the last 10 minutes |
| green disc | idle |
| gray ring | nothing recent, or nothing found |

With several at once the most urgent one shows: needs you, then error, then working. Click the icon for each tool's state,
model and last activity. Right-click it for notifications, starting with Windows (both off at first) and Quit.

## Install

Needs Windows and the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0). In PowerShell:

```powershell
irm https://raw.githubusercontent.com/cfdfireman/Claude-Live-Status/main/tray/install.ps1 | iex
```

It downloads the source, builds it, puts it into `%LOCALAPPDATA%\Programs\LiveStatusTray`, adds it to the Start menu and
starts it. Run it again to update. To remove it, turn off "Start with Windows", quit it, and delete that folder and the
Start menu entry.

## Build it yourself

To run a built copy, the .NET 11 Desktop Runtime is enough.

```
dotnet publish tray/LiveStatusTray.csproj -c Release -o tray/dist
dotnet run --project tray/tests
```

`dotnet run --project tray/tests -- live` says once what is found on this computer.

## What it reads

Only files on this computer, only for reading, and nothing is sent anywhere. Kept are the model, the time and whether the
turn is over, never what was said.

- **Claude Code:** `~/.claude/projects` (or `CLAUDE_CONFIG_DIR`)
- **Gemini CLI and Antigravity:** `~/.gemini` (or `GEMINI_CLI_HOME`)
- **Hermes Agent:** `state.db` in `%LOCALAPPDATA%\hermes` or `~/.hermes` (or `HERMES_HOME`)

## Good to know

- "Needs you" covers questions and plans of Claude Code. A plain permission prompt still shows as working.
- Chats in a browser and the Gemini desktop app are not seen.
- A tool that ends in the middle of a turn shows as working for up to 10 minutes.
- A Hermes folder set with `/live-status hermes folder` is not known here; use `HERMES_HOME`.
- `src/Gemini.cs` and `src/Hermes.cs` are ported from `hooks/others`. A change in one place belongs in the other too.
