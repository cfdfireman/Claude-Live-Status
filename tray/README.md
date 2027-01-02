# Live Status Tray

A small Windows app that shows in the system tray, and on a floating island if you like, which of your AI coding tools is at
work: Claude Code, Codex, Gemini, GitHub Copilot, Cursor, OpenCode, Cline, Roo Code, Kilo Code and Hermes Agent. It is separate from the plugin: installing the plugin does not install it.

The icon is a glass jar of embers. In the list and on the island a smaller sign says the same.

| The jar by the clock | Sign in the list | Meaning |
|---|---|---|
| orange embers that rise and fall | turning arc | at least one tool is working |
| yellow, `!` in a disc | yellow, `!` | a tool needs you |
| yellow, `!` in a ring | yellow ring, `!` | a tool may need you: a call has had no answer for 20 seconds, which is an approval or a slow command |
| red, a cross | red cross | a tool stopped with an error in the last 10 minutes |
| low green embers | green disc | idle |
| empty, with a gray lid | gray ring | nothing recent, or nothing found |

With several at once the most urgent one shows: needs you, may need you, error, then working. Click the icon for each tool's state,
model and last activity. With the island on the screen that list opens there, or comes to the front where it was open already: it is never there twice. For Claude Code its steps show as well, with its agents and their own steps beneath. Where Claude or an
agent keeps no list of steps, you see what it is doing right now, such as "Edit Cart.cs". Beneath stand the commands
it runs in the background.

An agent shows as in the plugin's panel: its trade and model, what it is doing, its task, the time so far and a bar. About how long is
left, and how many steps are pending, stands beside it as soon as there is something to go by: the steps it has done, the progress
it tells itself, or how long agents of its kind took before. It is a guess, marked with "≈".
A session without a list of steps shows a rough guess from how long your earlier turns took after prompts of about this length, and the range in which half of such turns
ended: "≈ 7 min left, often 4–10 min". The app checks such guesses against what really came; the settings show how often they were right, under "Time left" on the page General.

**Go to it:** a session with a small arrow beside its name takes you to its window when you click it, and so does a click on a notification. Claude's desktop app, Claude Code in VS Code
and Codex open at the very session where they have a link for it. Otherwise the window comes to the front, and you choose the tab yourself. Where the app can't tell which window it is, there is no arrow.
The × puts a session away that is done, failed or needs you, until something new happens in it. Nothing is deleted.

**What the plugin's panel shows, this list shows too:**

- **Usage limits** of Claude and Codex, with a bar each, when they start anew, and whether they last at the present pace. Codex writes its
  limits down itself. Claude Code gives them only to a plugin, so for Claude's you need the plugin of this repository, 1.15.0 or later.
  With an older one the list says so, and a click copies the line that updates it.
- **Tokens** a session has used so far, without what came from the cache: Claude, Codex, Gemini and Hermes.
- **Suggestions** that Claude's agents made on the way. One line opens the list, and a click on one copies it, to paste into your prompt.
- **Looked up on the internet:** what Claude Code, Codex and Gemini CLI searched, opened or fetched by themselves, also with a command such as `curl`: what for, where and why. One line opens the list.
- **Road map:** where the project's folder has a `docs/roadmap.json`, how far it is, about how long it still takes, and at once what waits
  for your approval. A click on that copies the words of approval.

- **Data on its way:** at the top, which way data flows between the internet, your Emberjar server and this PC. Blue comes to you, orange
  goes out, and dots run along a line while it is in use. The words beneath say what it was last. Direct web lookups are seen for Claude Code,
  Codex and Gemini CLI, by their own logs; so is when they ask their AI model and get an answer, but not how much. What an agent fetches with a command is not seen. Without a server the row shows only while a tool uses the web.

Each session has a block of its own: its name, its project and the program it runs in, and a bar in the color of its state.
A thin strip beneath has a piece for each step and agent, green once done, orange at work, red if it failed and grey still to come, with the percentage above it. What is
done is out of the way: "15 finished agents" or "3 steps done" is one line, and a click on it opens the list with the time each took.
A list longer than the screen scrolls with the mouse wheel. Drag its edges to make it larger or smaller; a double-click on an edge gives it its usual size back. Drag it by any other place to move it: it opens there again next time. The island closes by the arrow at its top or by a click on a tool's row.

Each tool has a little figure that acts out its state: at the laptop, asking, glad, in trouble or asleep. Claude's is the one of the
panel. They can be switched off in the settings, and stand still where Windows is set to show no animations. How often a second they, the
icon and the island move is set there too, from 1 to 5 (2 at first): less often spares the processor.

Right-click it for a short menu: **Show status**, **Open Emberjar** (or **Connect to Emberjar...** as long as there is no server),
**Vault...** (with a server only), **Floating island**, **Settings...**, **Check for updates now** and **Quit**. All else stands in the settings, once.

The floating island is a small pill with the tool at work and its step, above all other windows unless you choose otherwise. Click it for the full
list, drag it anywhere, or onto the taskbar to pin it there. Pinned, it sits small to the left of the arrow for hidden icons: the most urgent tool, one short
thing about it and how many others are at work. It is always there, also while nothing works and while the list is open; a click on it opens and closes the list, which you can drag anywhere. To take it off the taskbar, close the list and pull the pill away, or press the pin. It moves along with the icons, and gets smaller where programs need the room. Where Start11 or the like draws the
taskbar's buttons, nobody tells where those end: the pill then keeps its size, and can be dragged along the taskbar if it covers one. Close to an edge of the screen it stays at that edge, also when its size changes. It never takes the keyboard from the window you work in, unless you set it to be on top
only when you click it.

Four small buttons stand at the foot of the list, and at the top of the open island: your Emberjar server in the browser, do not disturb for an hour,
pin to the taskbar, and the settings. Press do not disturb or the pin again to undo it.

The settings have four pages. The window opens on the one you had open last, and Ctrl and Tab goes through them:

- **AI tools:** which AI tools to watch, and which apps to include (desktop apps, terminal, VS Code, Android Studio, JetBrains IDEs, Cursor). Files
  of a tool that is off are not read. Tools that were not found here are behind "Show those not found".
  - **Choose CPUs...** says which CPUs AI tools may use, such as 4-12: for all of them together, or for each tool by itself, which then goes before the
    common choice. Type ranges, click single CPUs, or use the buttons (performance and efficiency cores have one each, where the processor has both). The numbers are those of
    the Task Manager, and the app asks Windows for the cores of each PC anew, so that nothing has to be set up. All that a tool starts, such as builds and
    tests, is held as well. Only the CPUs are changed, not the priority. Every program gets its CPUs back when you take the choice away or quit this app.
    It can't hold a tool that runs as administrator, or one that runs inside an editor itself, such as Copilot in VS Code. PCs with more than 64 CPUs are left out.
    Restart Ollama, LM Studio or Jan after a change, as they count the CPUs at their start.
- **Island:**
  - **On top of other windows:** "Always", "While a tool works or needs me" (at rest it goes behind the window you use) or
    "Only when I click it" (the next window you click can cover it; a click on the tray icon brings it back). Pinned to the taskbar it is always on top.
  - **Games and full screens:** the island hides while a game, film or other program fills its screen, and comes back after. The app keeps
    running meanwhile. This can be switched off. A game in a window that does not fill the screen is not noticed: use "Only when I click it" there.
  - **Compact or expanded:** "When a tool starts working" lets the island open to the full list by itself. It closes again
    8 seconds after all rest, but not while your mouse is on it. With "Hide it while nothing is working" it is then out of sight until the next work begins. Pinned to the taskbar it stays there, and compact.
  - **Open it when the pointer rests on it**, off at first: the list opens without a click, and closes when the pointer leaves it.
  - **Beside the step it shows** the time left, the time so far, the steps done, or nothing.
  - **Let me share it in meetings**, off at first: "Live status island" then stands among the windows that Teams, Discord, Zoom, OBS and others offer when you share
    a window. It stays on the screen meanwhile, also while nothing works. When you share the whole screen it is seen anyway.
  - **Usual size and place** undoes where you dragged the list and its edges.
- **Emberjar:** the connection with your own server, and what goes there (below).
- **Look:** light or dark colors, the same as Windows, or the warm ones of Emberjar, the **font** of the list and the island (the monospaced ones come first), the **text size** from
  75 to 150 %, the **corner radius** from 0 (square) to 24, the glass effect and the little figures.
  **Glass effect** lets what is behind the list and the island shine through: "Frosted (Acrylic)", which it is at first, "Desktop tint (Mica)", "Clear glass" or "Off". Three
  sliders set the opacity (75 to 95 %), the sheen and the edge rim, a small picture shows the result at once, and "Reset defaults" undoes all of it, also the font, the text size and the corners. Words get darker or
  lighter as needed, so that they can be read over a white window as well as a black one.
  **Test with sample agents** plays about a minute and a half of made-up work in place of your real tools: two Claude sessions with
  four agents, Codex, Copilot and Gemini, through every state in the table above. Press it again to stop. It writes sample session
  files to a temporary folder, which the app reads as it reads real ones, and removes them afterwards. No AI is used.
- **General:** a notification and a tone, both off at first (if the plugin plays its own tone, you would hear both), with a switch for each kind: done, needs you,
  stopped with an error, may be stuck or full, and a usage limit that is used up or back. There is none for a session whose window is in front, unless you switch that off. "Do not disturb" keeps all of them quiet
  for an hour, until 8 in the morning, or until you switch it off. Also
  **Start with Windows**, off at first, and automatic updates.

## What each tool tells

| Tool | Working, done | Needs you | Steps |
|---|---|---|---|
| Claude Code | yes | questions and plans, not permission prompts | yes, with agents |
| Codex | yes | its questions; "may need you" for approvals | if its plan tool is on, with agents |
| GitHub Copilot (CLI, app, agent in VS Code) | yes | yes | agents |
| GitHub Copilot (chat panel in VS Code) | delayed: VS Code saves it about once a minute | delayed | yes |
| Gemini CLI, Antigravity | yes | no | no |
| Cursor | yes | its questions | yes |
| OpenCode | yes | its questions; "may need you" for permissions | yes, with agents |
| Kilo Code | yes | as OpenCode | yes |
| Cline, Roo Code | yes | in older Cline and Roo | no |
| Hermes Agent | yes | no | no |
| LM Studio, Jan | yes | no | no |
| Ollama | which model is loaded; it does not tell when one computes | no | no |

**When a tool is stuck:** for Claude Code and Codex the list warns when the same command or change comes again and again, when a command has run far
longer than such commands do, and when the tool's memory is nearly full, so that it will soon forget how the work began. These are guesses.

**Android Studio:** Claude Code and Codex agents in it are seen by their own files. Whether a session runs in Android Studio is known
for Claude Code; Codex may show under another name. The Gemini that is built into Android Studio writes nothing that can be read.

**Permissions:** "Ask me here when a tool needs permission" in the settings under AI tools, off until you switch it on, lets you answer Claude Code and Codex from a window by the island. It shows all of what
the tool wants to do, and you press "Allow once", "Deny" or "Answer there". Read it first: a yes runs it. No key says yes, the buttons count only after a second, and a long text has to be scrolled to its end before it can be allowed.
Without an answer, which is after 110 seconds for Claude Code and 50 for Codex, the tool asks as it always does. It also asks by itself while its own window is in front, during games and full screens, and with "Do not disturb" on. Codex shows its own question only
after the window here is gone. Questions with a choice of answers, and plans, stay in the tool. It adds one entry to
`~/.claude/settings.json` and `~/.codex/hooks.json`; type `/hooks` in Codex once to allow it. It counts for sessions started after that. Nothing of it is kept or sent anywhere. What a rule of yours forbids stays forbidden.
Denying was tried with the real Claude Code. Codex has not been tried yet.

**Cursor hooks:** Cursor's own files name no model. "Exact status by hooks" in the settings adds two entries to
`~/.cursor/hooks.json`, by which Cursor tells this app when a prompt is sent and when a turn ends. Your other hooks stay as they are,
and the file as it was is kept beside it. The prompt is handed over too, but not kept. The Grok Build terminal agent reads the same
file, so its sessions show under Cursor. Switch it off before you remove the app.

Claude Code was tried live, also in Android Studio: in its terminal, and with an agent from its agent panel. Codex 0.180, OpenCode 2.6 and Copilot CLI 1.0 were run for real, with an approval each, against a
stand-in model. The other readers were written from the tools' source code or from what others found out about their files, and
tested with samples. If one shows something wrong, please open an issue.

## Install

Needs 64-bit Windows 10 or 11 and nothing else. In PowerShell:

```powershell
irm https://raw.githubusercontent.com/cfdfireman/Claude-Live-Status/main/tray/install.ps1 | iex
```

It downloads the ready-built app (about 55 MB, .NET is in it), checks it, puts it into `%LOCALAPPDATA%\Programs\LiveStatusTray`, adds it to the Start menu and
starts it.

From 0.4.0 on it updates itself: every six hours it asks GitHub for a newer release, checks the file against the checksum GitHub
gives for it, and restarts when you are not looking at it. If the new version does not start, the old one comes back. "Check for updates now" in the icon's menu does it at once. Switch it off
in the settings under "Update automatically"; then run the command above again to update. A copy you built yourself does not
update itself.

To remove it, press "Disconnect" if it is connected to a server, turn off "Exact status by hooks", "Ask me here when a tool needs permission" and "Start with Windows", quit it, and delete that folder and the
Start menu entry.

## Build it yourself

Needs the .NET 11 SDK.

```
dotnet publish tray/LiveStatusTray.csproj -c Release -o tray/dist
dotnet run --project tray/tests
```

`tray/release.ps1` prepares a new version for the installer; the steps are at its top.

`dotnet run --project tray/tests -- live` says once what is found on this computer.

## All computers in one place

[Emberjar](https://github.com/cfdfireman/emberjar) is the companion for a server of your own, for example an LXC container on Proxmox:
the AI tools of all your computers on one page, and shared docs for them. To add this computer, run the line your server shows under
"Connect". Or choose "Connect to Emberjar..." in the icon's menu, press "Find it on my network" or type your server's address, then type the code and press Connect.
From then on "Open Emberjar" in the icon's menu brings you to it.

Once your server has a certificate for https (Emberjar 0.3.0 or later), the app moves over to the encrypted address by itself, with the AI tools it connected. Your server has to
prove first that the address is its own. If https is switched off again, the app goes back, but only when your server proves that it wants that.

**Tasks from my server**, "Start AI tools on tasks" in the settings under Emberjar, off until you switch it on, lets your server's page (Emberjar 0.4.0 or later, with https) start Claude Code, Codex, Gemini CLI or Antigravity here on a task.
You choose the tools and the projects, and a window asks before each one, with all that the tool will be told. It works in a copy of the project, a git worktree on the branch
`emberjar/<task id>`, and nothing is merged. Your server sends the text of the task, never a command. For Antigravity its command line program `agy` is needed, which Android Studio brings along. Gemini CLI went into Antigravity: since June 18, 2026 it works only with a company's licence or a paid key, so it is listed only where it is installed. Stop on your server's page, switching it off, or quitting the app ends the tool with all that it started.
What it wrote is kept in `%LOCALAPPDATA%\LiveStatusTray\tasks`. Your server gets how it goes, what it cost and the last it said.

Sent are the states, models, programs, which AI tools are here and connected, when a tool talked to its model, and the names of projects, sessions, steps and agents, never what was said and no paths, except for docs for each prompt and the conversation history (both below).
"Disconnect" ends it. The app looks once a second and sends a report only when something changed, or else every 15 seconds, so that your server knows this computer is there; with
Emberjar 0.1.9 or later a clock that merely runs on is no change. The settings show how many went out in the last minute and why, and "Show the last report" shows the last one word for word.

**Your AI tools too:** "Connect my AI tools" in the settings writes one entry, `emberjar`, with your server's address and a key of its own, into the
settings of each AI tool found here: Claude Code, Codex, Gemini CLI, Antigravity, GitHub Copilot, Cursor, OpenCode, Kilo Code, Roo Code, Cline,
Hermes, Claude Desktop, Zed, Goose, Junie CLI, Qwen Code, Factory Droid, Kiro, Devin Desktop (Windsurf), Amp and Warp. Claude Desktop and Kiro can't reach a server
in your own network by themselves, so they start this app for it, which carries their questions to your server. All of them can then search your docs and the conversation history. All else in these files stays, and the file as it was is kept beside it, with `.before-emberjar` at
its end. A file with comments or in an unknown form is left alone. Your server's Connect page can start this too, and can take the entries out again;
the app then tells you. Switch off "Let my server's page set this PC up" to forbid it. Android Studio, the other JetBrains programs, and Continue have to be connected by hand; LM Studio, Jan and AnythingLLM are connected like the others; your server's Connect page has the steps. The ChatGPT
desktop app uses the settings of Codex.

**Look in Emberjar first**, on by itself for each connected tool, which the app tells you: a few lines among the tool's own instructions for all projects
say to search the conversation history and the docs in Emberjar first. They stand in a file `emberjar.md` of their own where the tool reads such, or between two marks in
the tool's file (`AGENTS.md`, `GEMINI.md` and the like), with a copy of it as it was beside it. "Tell my AI tools to look in Emberjar first" in the settings takes
them out again, and so does "Disconnect". Lines you take out by hand stay out until you connect the tool anew. Cursor, Amp, Warp, Claude Desktop and Android Studio take such lines only in their own
windows. An AI decides itself which tool it calls: this makes it likely, not certain.

**Docs for each prompt**, on by itself once your server has answered, which the app tells you: name a library your project uses in a prompt, and the passages of its docs that fit go along
with it, without the AI having to ask. It adds one entry to the hooks of Claude Code
(`~/.claude/settings.json`), Codex (`~/.codex/hooks.json`; type `/hooks` there once to allow it) and Gemini CLI (`~/.gemini/settings.json`), where they
are set up. All else in these files stays, and the file as it was is kept beside it. "Look up docs for each prompt" in the settings switches it off, and it then stays off. While it is on, **each prompt is sent to your server**, up
to 8,000 characters, with the names of the packages in it that `package.json`, `requirements.txt` or `pyproject.toml` list. Your server uses it
for that one search and keeps nothing of it. Where you keep conversations on your server (below), up to two passages of earlier ones that share several telling words with the prompt go along too. If your server can't be reached, the prompt goes on without docs after two seconds. Cursor and
Copilot have no way to add something to a prompt. "Disconnect" takes the entries out again; do so before you remove the app.

**Conversation history**, off until you switch it on here or on your server's History page: what you and the AI tools write to each other goes to your
server, where all your connected tools can search it. "From now on" leaves out all that was said before; "Earlier ones too" sends that as well. It
works for Claude Code, Codex, Gemini CLI, Antigravity, GitHub Copilot with its chat in VS Code, Cursor, OpenCode, Kilo Code, Cline, Roo Code,
Hermes, Qwen Code, Goose and Continue, as far as they are ticked under "AI tools". Sent are the messages, up to 20,000 characters each, with the title, the name of the project's
folder and the time. Not sent are commands, their results, files the AI opened, its thinking and what agents say among themselves. What looks like
a password or key is replaced by `[secret]` before anything is sent; **the common kinds are recognized, not every one**. A server at a plain
address of numbers has to prove each time that it is yours. How far each conversation was sent stands beside the settings, in a file that ends
in `.history.json`. "Disconnect" ends it; what was sent stays on your server until you delete it there. Needs Emberjar 0.1.8.

**Costs**, on by itself with a server of version 0.2.0 or later: the app adds up the tokens that Claude Code, Codex, Gemini CLI, Qwen Code, OpenCode, Kilo Code,
Hermes, LM Studio and AnythingLLM write into their own logs, and your server's Costs page shows them by day, project, tool and computer, at the makers' API prices.
On a subscription that is not your bill. Sent are numbers with the names of the tool, the model and the project's folder. "Count tokens and costs" in the settings switches it off for this computer,
and "Count tokens and costs on this server" on that page for all.

**Vault**, for credentials, the tokens and keys your AI tools and scripts may use without seeing them: right-click the icon and choose "Vault...".
You pick a passphrase for this PC and get a recovery code; a master password is optional. An AI tool then runs, for example,
`emberjar run --with github-token --why "Newest release" -- gh release list`. A window shows you that command, its folder and the reason, and you
allow it once, for an hour, or not. This app runs it with the credential in an environment variable and hides the credential in what it prints:
the plain form and the common others (Base64, hex, for web addresses, for JSON, UTF-16), not every one. The `emberjar` program lies in
`%LOCALAPPDATA%\LiveStatusTray\bin`, which is added to your PATH while this PC is in the vault.

Credentials are locked here with AES-256-GCM before they go to your server, which can't open them. The key to them is on each PC, locked with its
passphrase (PBKDF2), and on your server, locked with the recovery code and the master password. After a new Windows either of these two brings
all back; without them and with no PC left in the vault, nobody can. It protects from AI tools that are careless or were tricked, not from
harmful software that runs under your name on this PC, nor from the command you allow. Use tokens you can replace, not your main passwords.
Needs Emberjar 0.1.14. Not on Linux yet, nor in the background program.

If your router gives your server another address, the app finds it again by itself within about a minute, with Emberjar 0.1.1 or later. It
looks only among the 254 addresses around the old one, only while this computer is in that same network, and your server has to prove that
it is the one this computer was paired with before anything is sent to it. A server in another part of the network, or with a name for an
address, is not looked for.

## What it reads

Only files on this computer, only for reading. Nothing of it is sent anywhere unless you pair it with a server of your own (above), and what was said only where you switched on the conversation history; else the only thing it asks the
net for is a newer version of itself, and your own network for a server when you press "Find it on my network". For the status, what was said is not kept; of an agent's words only the lines are read in which it tells its progress or makes a suggestion.
Kept are the model, the time and whether the turn is over, how long your prompts and turns were, the count of tokens, the usage limits, the names of steps, agents, sessions and project
folders, and for Claude Code what it is doing: the name of a file, or the few words Claude itself puts beside a command, never the
command. Those stay in memory and are gone when the app ends.
Suggestions never go to a server. What a tool looked up on the internet goes there only if you switch that on under Activity on your server's page. With each report goes how much of the processor, memory and disk is in use. Of a project's own files only its road map is read, from its folder.

- **Claude Code:** `~/.claude/projects` (or `CLAUDE_CONFIG_DIR`), and the limits the plugin keeps in `~/.claude/plugins/store`
- **Codex:** `~/.codex/sessions` (or `CODEX_HOME`)
- **Gemini CLI and Antigravity:** `~/.gemini` (or `GEMINI_CLI_HOME`)
- **GitHub Copilot:** `~/.copilot/session-state` (or `COPILOT_HOME`) and VS Code's `chatSessions`
- **Cursor:** `~/.cursor/projects`
- **OpenCode and Kilo Code:** `opencode.db` and `kilo.db` in `~/.local/share`
- **Cline and Roo Code:** `~/.cline/data/sessions` and their folders in VS Code's `globalStorage`
- **LM Studio, Jan, AnythingLLM and Ollama:** `~/.lmstudio`, their data folders, and Ollama itself at its address on this PC
- **Hermes Agent:** `state.db` in `%LOCALAPPDATA%\hermes` or `~/.hermes` (or `HERMES_HOME`)

## Good to know

- Chats in a browser, the ChatGPT and Gemini desktop apps and plain Claude chats are not seen: they keep nothing readable here.
- A tool that ends in the middle of a turn shows as working for up to 10 minutes.
- A Hermes folder set with `/live-status hermes folder` is not known here; use `HERMES_HOME`.
- `src/Gemini.cs` and `src/Hermes.cs` are ported from `hooks/others`. A change in one place belongs in the other too.
