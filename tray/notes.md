Shows in the Windows taskbar, or on a floating island, which of your AI coding tools is at work.

**From 0.4.0 on it updates itself** within about six hours. To update at once, right-click the icon and choose **Check for updates now** (0.5.1 or later). To install it, run this in PowerShell. Needs 64-bit Windows and nothing else:

```powershell
irm https://raw.githubusercontent.com/cfdfireman/Claude-Live-Status/main/tray/install.ps1 | iex
```

New in 0.9.1: if Claude's usage limits can't be shown because the plugin is older than 1.15.0, the list says so. A click copies the line that updates the plugin.

Since 0.9.0 this app shows all that the plugin's panel shows:

- **Usage limits** of Claude and Codex, with bars and whether they last. Claude's need the plugin 1.15.0 or later.
- **Progress bars** as in the panel: a thin strip with a piece for each step and agent, the percentage, and a fine bar under the step in hand.
- **Tokens** used by each session, for Claude, Codex, Gemini and Hermes.
- **Suggestions** of Claude's agents: a click copies one.
- **Road map** of a project, and what in it waits for your approval.
- **Docs for each prompt is now on by itself** once this app is connected to your own Emberjar hub. Each prompt then goes to that hub for one search, and is not kept. The app tells you when it switches this on, and the settings switch it off.
- **A tone** when a tool is done or needs you. Off at first, in the settings.

The app is not code-signed, so Windows may warn when `LiveStatusTray.exe` is downloaded and opened by hand.
