# <img src="images/live-status-icon.svg" alt="" width="40" align="top"> Claude Live Status

A side panel for Claude Code that shows who is working, on what, and how long it will take. In English and German. [Deutsche Anleitung](README.de.md)

![The panel twice: in the dark theme with a whole team at work, and in the light theme with a phase to approve and suggestions to pick](images/live-status.png)

*Example data. A community plugin, not made by Anthropic.*

Based on [Claude Live Status](https://github.com/kromminga15-prog/Claude-Live-Status) by Cyberbot, with cards for Gemini and Hermes Agent added. Install only one of the two: they share their name and their command.

## Install

**In the desktop app:** click **+** next to the prompt box → **Plugins** → **Add marketplace**, enter `cfdfireman/Claude-Live-Status`, then click **Add plugin**. The `/plugin install` command below does not work there; it only opens the plugin window.

**In a terminal** (PowerShell, Terminal), not in the Claude prompt. The desktop app on the same computer picks it up too:

```
claude plugin install live-status --marketplace cfdfireman/Claude-Live-Status
```

**In Claude Code running in a terminal:** press `y` to add the marketplace, then choose where to install with Enter.

```
/plugin install live-status --marketplace cfdfireman/Claude-Live-Status
```

Then start a new session.

## What's new in 1.15

- **Usage limits for the tray app:** the plugin keeps the percentages and reset times, so that Live Status Tray 0.9.0 or later can show them too.

Since 1.14:

- **The project picture is off by default.** `/live-status picture on` brings it back.

Since 1.13:

- **Subtasks:** each agent's own steps, and the agents it started, stand beneath it.
- **[Live Status Tray](tray/README.md):** a separate small Windows app that shows the same from the taskbar, or on a floating island, also for Codex, Copilot, Cursor, OpenCode and others.

Since 1.12:

- Two new cards for **Gemini** and **Hermes Agent**: whether it is at work, its model, its last activity and its tokens. Each shows only where the tool is set up; otherwise the panel stays as it was.

All changes: [CHANGELOG](CHANGELOG.md).

To update, run both commands, then restart Claude Code:

```
claude plugin marketplace update live-status-gemini-hermes
claude plugin update live-status@live-status-gemini-hermes
```

## What the panel shows

- **Usage limits:** 5 hours and week, when they reset, and whether they last at your pace.
- **Agents:** an animated figure for each trade, what it is doing, for how long, and an estimate of the time left.
- **Steps** of the current task: done, running and still to come. An agent's own steps stand beneath it, and so do the agents it started.
- **Gemini** and **Hermes Agent**, each only where it is set up: state, model, last activity and the tokens of the latest session.
- **Suggestions** the agents had along the way. Pick some and they go into your prompt box; you send them yourself.
- **The newest picture** of your project, if you switch it on with `/live-status picture on`. Leaf through the last twelve, or click one to open it in full size.
- **Road map** of the whole project, with the hours still ahead. When a phase waits for your approval, a card with a button shows up.

A short tone sounds when Claude is done or needs you. The bell beside "Agents" turns it off.

## Arrange it your way

The two small arrows at the top right of each card move it up or down. The order is kept for all sessions.

| Command | What it does |
|---|---|
| `/live-status` | shows or hides the panel; `/reload-plugins` brings it back too |
| `/live-status en`, `de`, `auto` | sets the language |
| `/live-status reset` | puts the cards back in their first order |
| `/live-status picture on`, `off` | shows the newest picture of your project, or not (`off`, the default) |
| `/live-status gemini on`, `off`, `auto` | shows the Gemini card always, never, or where Gemini is set up (`auto`, the default) |
| `/live-status hermes on`, `off`, `auto` | the same for the Hermes card |
| `/live-status hermes folder <path>`, `hermes folder auto` | says where Hermes keeps its data, or lets the panel find it |

## Your road map

Put a file `docs/roadmap.json` into your project. The panel follows it as it changes.

```json
{
  "goal": "A playable demo of 30 minutes",
  "phases": [
    { "name": "Phase 1: Movement", "state": "done" },
    { "name": "Phase 2: Combat", "state": "review" },
    {
      "name": "Phase 3: Open world",
      "state": "running",
      "hours": [4, 6],
      "steps": [{ "name": "Terrain", "done": true }, { "name": "Castle" }]
    },
    { "name": "Phase 4: Release", "state": "open", "hours": [2, 3] }
  ]
}
```

`state` is `done`, `review` (waits for your approval), `running` or `open`. Without such a file the card is left out.

## Gemini and Hermes

Violet stands for Gemini, green for Hermes, and coral for Claude once one of the two is shown.

- **Gemini** is read from the session logs of the Antigravity CLI, the Antigravity app and the Gemini CLI, all in `~/.gemini` (`GEMINI_CLI_HOME` is followed for the Gemini CLI). The latest session shows. The **Gemini desktop app** keeps no status that could be read, so it does not count.
- **Hermes** is read from its `state.db`, in `HERMES_HOME`, `%LOCALAPPDATA%\hermes` or `~/.hermes`; of several profiles the latest one shows. It has to be a folder on this computer: Hermes on another machine cannot be shown. On a Mac and on Linux this needs `sqlite3`, which a Mac has.
- **Only read, never written.** No sign-in data, keys or settings files are opened, nothing is sent anywhere, and of your conversations nothing is shown or kept.
- **No made-up numbers.** What a tool does not write down is left out. Neither writes down a quota, so there is no bar for it. "Working" and "idle" follow from the last entry of the log; after ten quiet minutes in the middle of a task the card says "no recent activity".

## Good to know

- It runs in the **desktop app on Windows and on a Mac**, with full support for both. Elsewhere the panel may look different; terminals and other surfaces show the same content as text, without the arrows for the order.
- **Project pictures** are off until you switch them on. They are found on Windows and on a Mac in every folder but your home folder and whole drives. A small script that runs along (PowerShell on Windows, zsh on a Mac) looks for them in your project folder. The pictures stay on your computer.
- **Agents are asked to report.** The plugin adds a short note to each subagent's task, asking for a progress line and optional suggestions. That is where the percentages come from, and it costs a few extra tokens for each agent.
- The time left is an estimate.

## What else is in it

- **Clawd above the prompt box**, taken from [busy-clawd 1.3.3](https://github.com/samyin999/busy-clawd) by samyin999.

If you already have busy-clawd installed, turn it off, or Clawd will be there twice.

The file tree that came with it up to version 1.8.0 is gone. If you want it, install [filetree](https://github.com/data-goblin/claude-code-filetree) by Kurt Buhler.

## Working on it

`claude plugin test .` runs the tests of the plugin. In `tools`, after `npm install`, `npm run check` adds a check against real SQLite databases (Node 24 or later), and `npm run coverage` measures how much of the code the tests run.

## Licence

MIT, see [LICENSE](LICENSE). Clawd and a few helper functions from filetree (`hooks/system.ts`) are under the MIT licence too, see [licenses](licenses). The tones are cut from "100 CC0 SFX" by rubberduck (OpenGameArt, CC0).
