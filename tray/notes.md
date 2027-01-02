Shows in the Windows taskbar, or on a floating island, which of your AI coding tools is at work.

**From 0.4.0 on it updates itself** within about six hours. To update at once, right-click the icon and choose **Check for updates now** (0.5.1 or later). To install it, run this in PowerShell. Needs 64-bit Windows and nothing else:

```powershell
irm https://raw.githubusercontent.com/cfdfireman/Claude-Live-Status/main/tray/install.ps1 | iex
```

New in 0.27.0:

- **Choose the CPUs for your AI tools.** In the settings under AI tools, press "Choose CPUs...". Type a range such as 4-12 or click single CPUs, for all AI tools together or for each tool by itself. The rest stays free for a game or other work. The app finds the cores of each PC by itself, and shows which are performance and efficiency cores where there are both.
- **Share the island in a meeting.** With "Let me share it in meetings" in the settings under Island, "Live status island" stands among the windows you can choose in Teams, Discord, Zoom, OBS and others.
- **Your own look.** A new page "Look" in the settings has the font (also monospaced ones), the text size from 75 to 150 % and the corner radius from 0 to 24. Colors, glass and the little figures moved there from General.

New in 0.26.0:

- **The open list can be moved again.** Drag it anywhere, whether you opened it from the icon or from the pill on the taskbar. It opens there again next time. Drop it back where it was, or press "Usual size and place" in the settings under Island, and it stands by the taskbar or the icon as before.
- **Pinned to the taskbar, the pill is always there.** "Hide it while nothing is working" used to hide it there too, so that it seemed not to be pinned at all. It now also stays on the taskbar while the list is open; a click on it closes the list.

New in 0.25.0:

- **Glass:** the list and the island let what is behind them shine through, frosted at first. Choose the kind and how strong it is in the settings under General, or switch it off there. Words stay readable over light and dark windows.
- **Four quick buttons** at the foot of the list and at the top of the open island: your Emberjar server, do not disturb for an hour, pin to the taskbar, and the settings.
- **The colors of Emberjar:** choose "Emberjar warm" under Colors.
- **Windows that ask for your yes show every word.** Long names of tools, folders and credentials are no longer cut off. They also fit small screens: the text box gets smaller first, then the window scrolls.
- **Gemini CLI** is offered for tasks only where it is installed. Google moved it into Antigravity, and private accounts can no longer use it.

New in 0.24.0:

- **Gemini CLI and Antigravity can work on tasks from your server,** like Claude Code and Codex. Tick them in the settings under Emberjar, below "Start AI tools on tasks". Gemini CLI may only edit files. Antigravity also runs commands, in its sandbox and without the network; it needs its command line program `agy`, which Android Studio brings along.

New in 0.23.0:

- **A new icon by the clock:** a glass jar of embers. They rise and fall while a tool works, stand low when all is done, and a badge shows when a tool needs you or has failed. It fits a light and a dark taskbar. The signs in the list and on the island stay as they were.
- **The list opens once only.** With the island on the screen, a click on the icon opens the list there, or brings it to the front if it was open. Before, a second list opened beside it.
- **Does your app stay on 0.21.0 or older?** Run the line above once. Where Claude's desktop app reaches Emberjar through this app, those versions could not replace themselves. From 0.22.0 on they can.

New in 0.22.0:

- **The list no longer gets stuck open.** It now also closes where Windows never gave it the focus, as soon as you click elsewhere.
- **A better pin to the taskbar:** the island sits left of the arrow for hidden icons, in a small form of its own: the most urgent tool, one short thing about it and how many others are at work. It moves along with your icons and gets smaller when your programs need the room (not with Start11, which tells nobody where its buttons end). Pinned, it stays small even with "Expanded"; a click opens the full list. Who dragged it to another place keeps that place.
- **The whole app was checked, and over 40 faults were mended,** each with a test where one is possible. Among them: Alt and F4 ended the island for good, a download that stalled blocked all later updates, half an emoji or a log written twice confused a session, agents that asked for you were not noticed, and lines taken out of an AI tool's own instructions came back.
- **Your key goes to your server only:** if its address belongs to another machine one day, that one has to prove itself before this app sends anything.
- **Commands with a credential** tell you when the AI tool passes input along that you can't see, and then never run for an hour without asking.
- **AI tools that reach Emberjar through this app**, such as Claude Desktop, always get an answer now, if only an error. Before, one could wait half an hour for nothing.
- **Costs can be switched off** on your server, from Emberjar 0.5.0 on. The line in the list is then gone.

New in 0.21.0:

- **Go to the session:** click a session with a small arrow, or a notification, and its window comes to the front. Claude's desktop app, VS Code and Codex open at the very session where they can. The × puts a session away until something new happens in it.
- **Notices as you want them:** a switch for each kind, news when a usage limit is used up or back, "Do not disturb", and none for the window you are in.
- **Time left, more honest:** guesses go by the length of your prompt, show the range in which half of such turns ended, and the settings tell how often they were right. They are still rough.
- **Allow or deny from the island:** Claude Code and Codex can ask you in a window here. Off until you switch on "Ask me here when a tool needs permission" in the settings under AI tools. Not tried with the real Codex yet.
- **The island:** opens under a resting pointer if you like, stays at the edge you put it, and shows the time left, the time so far or the steps.

New in 0.20.0:

- **A shorter menu:** a right-click on the icon shows 7 entries at most, where there were 12. What you set once stands in the settings only: pin to the taskbar, notifications, Start with Windows, the usual list size and the test with sample agents.
- **Settings in four tabs:** AI tools, Island, Emberjar and General. Each switch has its explanation right below it, and the window opens where you left it. On a small screen only the page scrolls.
- **The same names as on your server's page:** the app says "your server" instead of "hub", and "Vault..." in the menu is what "Credentials..." was.

New in 0.19.0:

- **Tasks from your Emberjar server:** press Run on a task on its page, and Claude Code or Codex on this PC does it, in a copy of the project and on a branch of its own. Nothing is merged for you.
- **Off until you switch it on here**, in the settings under "Tasks from my hub", where you also choose the tools and projects. A window shows all that the tool will be told, and asks each time: once, for an hour, or no.
- Needs Emberjar 0.4.0 with https. Codex has not been tried on a real task yet.

New in 0.18.0:

- **https by itself:** when your Emberjar server gets a certificate, the tray app moves over to the encrypted address, and takes the AI tools it connected along. The server has to prove first that the address is its own. If https is switched off again, it finds its way back.
- **Agents on the server's page** now show what each one does, how far it is and about how long it still needs, as in the tray app.

New in 0.17.0:

- **It warns you when a tool is stuck:** Claude or Codex goes around in circles, a command hangs, or the tool's memory is nearly full. The warning stands in the list, on the island and, if you like, comes as a message.
- **Your own models:** Ollama, LM Studio and Jan show in the list, and count as free. LM Studio, Jan and AnythingLLM are connected with your Emberjar server like the other tools.
- **Costs:** with an Emberjar server of version 0.2.0, a line tells what today's tokens would cost by API. "Count tokens and costs" in the settings switches it off.

New in 0.16.0:

- **No more island over your games:** the floating island hides while a game, film or other program fills its screen, and comes back after. The app keeps running. You can switch this off in the settings.
- **You choose when it is on top:** always, while a tool works or needs you, or only when you click it. See "On top of other windows" in the settings, under "Floating island".

New in 0.15.0:

- **Credentials your AI tools can use without seeing them:** right-click the icon and choose "Credentials...". Tokens and keys are locked on this PC before they go to your hub, which can't open them. An AI tool asks with `emberjar run --with <name> -- <command>`; you see the exact command and allow it once, for an hour, or not. The app runs it and hides the credential in the output.
- **Ways back in:** a recovery code, and a master password if you like, open the vault again after a new Windows or with the passphrase forgotten. Another PC gets in by a code.
- Needs Emberjar 0.1.14. For tokens you can replace, not for your main passwords.

New in 0.14.1:

- **The lines in "your data" move whenever data flows:** until now the dots on the floating island stood still while no AI tool was at work on this PC, even though the line was lit, for example when another computer used the hub.

New in 0.14.0:

- **Where your AI tools looked things up:** a session in Claude Code, Codex or Gemini CLI now has a row "Looked up on the internet". Click it to see what was looked up, where and why. That stays on this PC, unless you ask for it on the Activity page of your hub.
- **System resources:** the Live page of your hub can show how much of this PC's processor, memory and disk is in use. Both need Emberjar 0.1.13.

New in 0.13.0:

- **Your AI tools look in Emberjar first:** each connected tool now gets a few marked lines in its own instructions: search the conversation history and the docs first, whichever AI tool the conversation was held with. The app tells you when it adds them, a copy of each file is kept, and "Tell my AI tools to look in Emberjar first" in the settings takes them out again. An AI still decides itself what it calls.
- **Earlier conversations come along:** where you keep conversations on your hub, passages that fit your prompt go along with it, as docs do, in Claude Code, Codex and Gemini CLI. Needs Emberjar 0.1.9.
- **More AI tools:** "Connect my AI tools" now also knows Claude Desktop, Zed, Goose, Junie CLI, Qwen Code, Factory Droid, Kiro, Devin Desktop (Windsurf), Amp and Warp. Conversations held in Qwen Code, Goose and Continue join the history.
- **Far less traffic:** a status report goes out only when something really changed, or every 15 seconds, and packed. Until now a running clock alone made it send one each second. Needs Emberjar 0.1.9.
- **See what is sent:** the settings tell how many status reports went to your hub in the last minute and why, and show the last one word for word. In the picture of your data these reports are gray, so that they do not look like work.
- **When your hub gets another address,** the connected AI tools now follow as well.

New in 0.12.0:

- **Conversation history:** what you and your AI tools write to each other can go to your Emberjar hub, for all your tools to search. It is off until you choose "From now on" or "Earlier ones too" in the settings, or on the hub's History page. What looks like a password or key is taken out first; not every one can be recognized. Needs Emberjar 0.1.8.
- **"Let the hub's page set this PC up"** is the new name of "Let the hub's page connect AI tools here". It now also covers switching the history on. The app tells you when the page has changed something.
- **Updating the plugin:** the line the app copies now also works where Claude Code came with its desktop app or VS Code and a terminal does not know the word `claude`. Run it in PowerShell.
- **Data on its way:** the words beneath the picture now name docs and web pages first. Until now the constant talk of a tool with its AI model hid what your Emberjar hub was doing.
