Shows in the Windows taskbar, or on a floating island, which of your AI coding tools is at work.

**From 0.4.0 on it updates itself** within about six hours. To update at once, right-click the icon and choose **Check for updates now** (0.5.1 or later). To install it, run this in PowerShell. Needs 64-bit Windows and nothing else:

```powershell
irm https://raw.githubusercontent.com/cfdfireman/Claude-Live-Status/main/tray/install.ps1 | iex
```

New in 0.8.0:

- **Agents as in the plugin's panel:** trade, model, what each is doing, its task and a bar.
- **About how long is left** and how many steps are pending, for agents and lists of steps. A guess, marked with "≈".
- **Resizable:** drag the edges of the open list. A double-click on an edge gives it its usual size back.
- **Pin it to the taskbar:** drag the island onto it, or choose it in the icon's menu or the settings.
- **Docs for each prompt**, off at first: with an Emberjar hub, docs of the library you name go along with your prompt by themselves. For Claude Code, Codex and Gemini CLI. Needs the Emberjar version after 0.1.1.

The app is not code-signed, so Windows may warn when `LiveStatusTray.exe` is downloaded and opened by hand.
