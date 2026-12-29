# Changelog

[Deutsch](#deutsch)

## 1.15.0 (2026-12-29)

- **New:** the usage limits are kept in the plugin's own store, so that Live Status Tray 0.9.0 can show them too. Only the percentages and reset times.

## 1.14.0 (2026-12-29)

- **Changed:** the project picture is off by default, and then no folder is searched for one. `/live-status picture on` brings it back.

## 1.13.0 (2026-12-28)

- **New:** the steps an agent sets itself stand beneath it, and an agent another agent started stands beneath that one, marked with ↳. A click on an agent that is done lists all its steps.
- **Fixed:** tasks kept with Claude Code's own task tools (`TaskCreate`, `TaskUpdate`) did not show. They now do, like the desktop app's list.
- **New:** [Live Status Tray](tray/README.md), a separate Windows app that shows the same from the taskbar.

## 1.12.1 (2026-12-28)

- **Fixed (German):** the line with the tokens on the Gemini and Hermes cards was cut off at the usual width of the panel.
- The pictures in the manuals show the new cards.

## 1.12.0 (2026-12-28)

- **New:** cards for Gemini and Hermes Agent with state, model, last activity and tokens. Each shows only where the tool is set up; without either the panel is the same as before. They move with the arrows like the others, and show as text in terminals.
- **New:** `/live-status gemini on|off|auto`, `/live-status hermes on|off|auto` and `/live-status hermes folder <path>|auto`.
- Gemini is read from the logs of the Antigravity CLI, the Antigravity app and the Gemini CLI, Hermes from its database. Both are only read, and no sign-in data is opened. The Gemini desktop app keeps no status that could be read.
- **New:** an icon, and tools for working on the plugin: test coverage and a check against real databases.

## 1.11.1 (2026-12-28)

- **Better (Windows):** a large folder is looked through less often for pictures, as on a Mac, and so takes far less of the processor.

## 1.11.0 (2026-12-28)

- **Changed (Windows and Mac):** the picture card now shows in every project, also without git or Unreal; where there is no picture it says so. The home folder itself and whole drives are not searched.
- **Fixed:** after a change to a folder without pictures, those of the folder before no longer stay.
- **Better (Mac):** a large folder is looked through less often.
- Linux is unchanged.

## 1.10.1 (2026-12-28)

- **Fixed (Windows):** the cards now fit the panel at any width. They were a little too wide, so that text could be cut off at the right, and on a very wide panel they stopped at 720 pixels.
- **Better (Windows):** the margins at the left and the right of the cards are now narrow and equally wide, and the small arrows stand on the card.
- Mac and Linux are unchanged.

## 1.10.0 (2026-12-28)

The plugin now has full Mac support.

- **New (Mac):** project pictures now show on a Mac too.
- **Fixed (Mac):** on a very wide panel the cards no longer stop at 720 pixels.
- Windows and Linux are unchanged.

## 1.9.2 (2026-12-28)

- **Fixed (Mac):** the cards left a wide gap to the right edge of the panel. Windows and Linux are unchanged.

## 1.9.1 (2026-12-28)

- **Fixed:** an agent that ended while the plugin was reloading stayed "at work" in the panel for ever, and the tone at the end of a task stayed silent. The panel now checks its list against the agents that really run, after each reload and with each new task.
- **Fixed:** a tool call that ended unheard no longer counts as running in the next task.
- **Faster:** the road map file is no longer looked for after calls that only read or search.
- Tidied up: less duplicate code, no more type warnings, and a new test for the first fix.

## 1.9.0 (2026-12-28)

- **Removed:** the file tree with its "Files" pane, the command `/filetree` and all of its settings. The panel never needed it. If you want it, install [filetree](https://github.com/data-goblin/claude-code-filetree) by Kurt Buhler.

---

## Deutsch

### 1.15.0 (29.12.2026)

- **Neu:** Die Nutzungslimits werden im eigenen Speicher des Plugins abgelegt, damit Live Status Tray 0.9.0 sie auch zeigen kann. Nur Prozentwerte und Zeitpunkte des Neustarts.

### 1.14.0 (29.12.2026)

- **Geändert:** Das Projektbild ist von Haus aus aus, und dann wird auch kein Ordner danach durchsucht. `/live-status picture on` holt es zurück.

### 1.13.0 (28.12.2026)

- **Neu:** Die Schritte, die sich ein Agent selbst setzt, stehen unter ihm, und ein Agent, den ein anderer gestartet hat, steht unter diesem, mit ↳ davor. Ein Klick auf einen fertigen Agenten zeigt alle seine Schritte.
- **Behoben:** Aufgaben aus Claude Codes eigenen Werkzeugen (`TaskCreate`, `TaskUpdate`) wurden nicht gezeigt. Jetzt erscheinen sie wie die Liste der Desktop-App.
- **Neu:** [Live Status Tray](tray/README.md), eine eigene Windows-App, die dasselbe in der Taskleiste zeigt (auf Englisch).

### 1.12.1 (28.12.2026)

- **Behoben:** Die Zeile mit den Tokens auf den Karten für Gemini und Hermes war bei üblicher Breite des Panels abgeschnitten.
- Die Bilder in den Anleitungen zeigen die neuen Karten.

### 1.12.0 (28.12.2026)

- **Neu:** Karten für Gemini und Hermes Agent mit Zustand, Modell, letzter Aktivität und Tokens. Jede erscheint nur, wo das Werkzeug eingerichtet ist; ohne beide ist das Panel wie zuvor. Sie lassen sich mit den Pfeilen verschieben wie die anderen und stehen im Terminal als Text da.
- **Neu:** `/live-status gemini on|off|auto`, `/live-status hermes on|off|auto` und `/live-status hermes folder <Pfad>|auto`.
- Gemini wird aus den Protokollen von Antigravity CLI, Antigravity-App und Gemini CLI gelesen, Hermes aus seiner Datenbank. Beides wird nur gelesen, Anmeldedaten werden nicht geöffnet. Die Gemini-Desktop-App legt keinen lesbaren Status ab.
- **Neu:** ein Symbol, dazu Werkzeuge für die Arbeit am Plugin: Testabdeckung und eine Prüfung an echten Datenbanken.

### 1.11.1 (28.12.2026)

- **Besser (Windows):** Ein großer Ordner wird seltener nach Bildern durchsucht, wie auf dem Mac, und braucht dadurch viel weniger Rechenleistung.

### 1.11.0 (28.12.2026)

- **Geändert (Windows und Mac):** Die Bildkarte erscheint jetzt in jedem Projekt, auch ohne Git oder Unreal; gibt es kein Bild, steht das dort. Der Benutzerordner selbst und ganze Laufwerke werden nicht durchsucht.
- **Behoben:** Nach einem Wechsel in einen Ordner ohne Bilder bleiben die des vorigen Ordners nicht mehr stehen.
- **Besser (Mac):** Ein großer Ordner wird seltener durchsucht.
- Unter Linux ändert sich nichts.

### 1.10.1 (28.12.2026)

- **Behoben (Windows):** Die Karten passen jetzt bei jeder Breite ins Panel. Sie waren etwas zu breit, dadurch konnte rechts Text abgeschnitten werden, und bei sehr breitem Panel blieben sie bei 720 Pixeln stehen.
- **Verbessert (Windows):** Der Rand links und rechts der Karten ist jetzt schmal und gleich breit, und die kleinen Pfeile stehen auf der Karte.
- Unter Mac und Linux ändert sich nichts.

### 1.10.0 (28.12.2026)

Das Plugin hat jetzt volle Mac-Unterstützung.

- **Neu (Mac):** Projektbilder gibt es jetzt auch auf dem Mac.
- **Behoben (Mac):** Bei sehr breitem Panel bleiben die Karten nicht mehr bei 720 Pixeln stehen.
- Unter Windows und Linux ändert sich nichts.

### 1.9.2 (28.12.2026)

- **Behoben (Mac):** Zwischen den Karten und dem rechten Rand des Panels blieb eine breite Lücke. Unter Windows und Linux ändert sich nichts.

### 1.9.1 (28.12.2026)

- **Behoben:** Ein Agent, der während des Neuladens fertig wurde, blieb im Panel für immer „aktiv“, und der Ton am Ende einer Aufgabe blieb aus. Das Panel gleicht seine Liste jetzt nach jedem Neuladen und bei jeder neuen Aufgabe mit den wirklich laufenden Agenten ab.
- **Behoben:** Ein Werkzeugaufruf, dessen Ende das Panel nicht mitbekam, zählt in der nächsten Aufgabe nicht mehr als laufend.
- **Schneller:** Nach Aufrufen, die nur lesen oder suchen, wird nicht mehr nach der Fahrplan-Datei gesucht.
- Aufgeräumt: weniger doppelter Code, keine Typwarnungen mehr und ein neuer Test für den ersten Fehler.

### 1.9.0 (28.12.2026)

- **Entfernt:** der Dateibaum mit seinem Reiter „Files“, der Befehl `/filetree` und alle seine Einstellungen. Das Panel hat ihn nie gebraucht. Wer ihn möchte, installiert [filetree](https://github.com/data-goblin/claude-code-filetree) von Kurt Buhler.
