# <img src="images/live-status-icon.svg" alt="" width="40" align="top"> Claude Live Status

Ein Seitenpanel für Claude Code: Es zeigt, wer gerade arbeitet, woran und wie lange noch. Auf Deutsch und Englisch. [English manual](README.md)

![Das Panel zweimal: im dunklen Design mit einem ganzen Team bei der Arbeit und im hellen Design mit einer Phase zum Abnehmen und Vorschlägen zur Auswahl](images/live-status.de.png)

*Beispieldaten. Ein Plugin aus der Community, nicht von Anthropic.*

Beruht auf [Claude Live Status](https://github.com/kromminga15-prog/Claude-Live-Status) von Cyberbot, ergänzt um Karten für Gemini und Hermes Agent. Installiere nur eines von beiden: Name und Befehl sind gleich.

## Installieren

**In der Desktop-App:** **+** neben dem Eingabefeld → **Plugins** → **Add marketplace**, dort `cfdfireman/Claude-Live-Status` eingeben, dann **Add plugin**. Der Befehl `/plugin install` weiter unten geht dort nicht; er öffnet nur das Plugin-Fenster.

**Im Terminal** (PowerShell, Terminal), nicht im Eingabefeld von Claude. Die Desktop-App auf demselben Computer übernimmt es:

```
claude plugin install live-status --marketplace cfdfireman/Claude-Live-Status
```

**In Claude Code im Terminal:** mit `y` den Marketplace hinzufügen, dann mit Enter wählen, wo installiert wird.

```
/plugin install live-status --marketplace cfdfireman/Claude-Live-Status
```

Danach eine neue Sitzung starten.

## Neu in 1.15

- **Nutzungslimits für die Tray-App:** Das Plugin legt Prozentwerte und Zeitpunkte des Neustarts ab, damit Live Status Tray ab 0.9.0 sie auch zeigen kann.

Seit 1.14:

- **Das Projektbild ist standardmäßig aus.** `/live-status picture on` holt es zurück.

Seit 1.13:

- **Unteraufgaben:** Die Schritte jedes Agenten und die Agenten, die er gestartet hat, stehen unter ihm.
- **[Live Status Tray](tray/README.md):** eine eigene kleine Windows-App, die dasselbe in der Taskleiste oder auf einer schwebenden Insel zeigt, auch für Codex, Copilot, Cursor, OpenCode und andere.

Seit 1.12:

- Zwei neue Karten für **Gemini** und **Hermes Agent**: ob gerade gearbeitet wird, das Modell, die letzte Aktivität und die Tokens. Jede erscheint nur, wo das Werkzeug eingerichtet ist; sonst bleibt das Panel, wie es war.

Alle Änderungen: [CHANGELOG](CHANGELOG.md#deutsch).

Zum Aktualisieren beide Befehle ausführen, danach Claude Code neu starten:

```
claude plugin marketplace update live-status-gemini-hermes
claude plugin update live-status@live-status-gemini-hermes
```

## Was das Panel zeigt

- **Nutzungslimit:** 5 Stunden und Woche, wann sie neu starten und ob sie bei deinem Tempo reichen.
- **Agenten:** für jedes Fach eine animierte Figur, was sie gerade tut, wie lange schon und ungefähr wie lange noch.
- **Schritte** der Aufgabe: geschafft, in Arbeit und noch offen. Die eigenen Schritte eines Agenten stehen unter ihm, ebenso die Agenten, die er gestartet hat.
- **Gemini** und **Hermes Agent**, jeweils nur, wo sie eingerichtet sind: Zustand, Modell, letzte Aktivität und die Tokens der neuesten Sitzung.
- **Vorschläge**, die den Agenten unterwegs kamen. Was du auswählst, kommt ins Eingabefeld; abschicken musst du es selbst.
- **Das neueste Bild** aus deinem Projekt, wenn du es mit `/live-status picture on` einschaltest. Du kannst durch die letzten zwölf blättern, ein Klick öffnet ein Bild groß.
- **Fahrplan** für das ganze Projekt mit den Stunden, die noch kommen. Wartet eine Phase auf deine Abnahme, erscheint eine Karte mit Knopf.

Ein kurzer Ton erklingt, wenn Claude fertig ist oder dich braucht. Die Glocke neben „Agenten“ schaltet ihn aus.

## Selbst sortieren

Die zwei kleinen Pfeile rechts oben an jeder Karte schieben sie nach oben oder unten. Die Reihenfolge gilt für alle Sitzungen.

| Befehl | Was er tut |
|---|---|
| `/live-status` | blendet das Panel ein oder aus; auch `/reload-plugins` holt es zurück |
| `/live-status de`, `en`, `auto` | stellt die Sprache ein |
| `/live-status reset` | stellt die ursprüngliche Reihenfolge wieder her |
| `/live-status picture on`, `off` | zeigt das neueste Bild deines Projekts oder nicht (`off`, die Voreinstellung) |
| `/live-status gemini on`, `off`, `auto` | zeigt die Gemini-Karte immer, nie oder dort, wo Gemini eingerichtet ist (`auto`, der Standard) |
| `/live-status hermes on`, `off`, `auto` | dasselbe für die Hermes-Karte |
| `/live-status hermes folder <Pfad>`, `hermes folder auto` | sagt, wo Hermes seine Daten hat, oder lässt das Panel selbst suchen |

## Dein Fahrplan

Leg eine Datei `docs/roadmap.json` in dein Projekt, das Beispiel steht in der [englischen Anleitung](README.md#your-road-map). Auf Deutsch geht auch `Docs/fahrplan.json` mit `ziel`, `phasen`, `stand` (`fertig`, `abnahme`, `läuft`, `offen`), `stunden` und `schritte`. Ohne Datei fehlt die Karte.

## Gemini und Hermes

Violett steht für Gemini, Grün für Hermes und Koralle für Claude, sobald eines der beiden zu sehen ist.

- **Gemini** wird aus den Sitzungsprotokollen von Antigravity CLI, Antigravity-App und Gemini CLI gelesen, alle in `~/.gemini` (für die Gemini CLI gilt auch `GEMINI_CLI_HOME`). Zu sehen ist die neueste Sitzung. Die **Gemini-Desktop-App** legt keinen lesbaren Status ab und zählt deshalb nicht.
- **Hermes** wird aus seiner `state.db` gelesen, in `HERMES_HOME`, `%LOCALAPPDATA%\hermes` oder `~/.hermes`; bei mehreren Profilen zählt das neueste. Es muss ein Ordner auf diesem Computer sein: Hermes auf einem anderen Rechner lässt sich nicht anzeigen. Auf dem Mac und unter Linux braucht es dafür `sqlite3`, das ein Mac schon hat.
- **Nur lesen, nie schreiben.** Anmeldedaten, Schlüssel und Einstellungsdateien werden nicht geöffnet, nichts wird verschickt, und aus deinen Gesprächen wird nichts angezeigt oder aufbewahrt.
- **Keine erfundenen Zahlen.** Was ein Werkzeug nicht aufschreibt, fehlt auf der Karte. Ein Kontingent schreibt keines der beiden auf, also gibt es dafür keinen Balken. „Arbeitet“ und „bereit“ ergeben sich aus dem letzten Eintrag im Protokoll; nach zehn stillen Minuten mitten in einer Aufgabe steht dort „länger still“.

## Gut zu wissen

- Es läuft in der **Desktop-App unter Windows und auf dem Mac**, beide werden voll unterstützt. Anderswo kann das Panel anders aussehen; Terminal und andere Oberflächen zeigen denselben Inhalt als Text, ohne die Pfeile für die Reihenfolge.
- **Projektbilder** sind aus, bis du sie einschaltest. Es findet sie unter Windows und auf dem Mac in jedem Ordner außer deinem Benutzerordner und ganzen Laufwerken. Ein mitlaufendes Skript (PowerShell unter Windows, zsh auf dem Mac) sucht sie in deinem Projektordner. Die Bilder bleiben auf deinem Rechner.
- **Agenten werden um Auskunft gebeten.** Das Plugin hängt an jeden Auftrag eines Unteragenten eine kurze Notiz mit der Bitte um eine Fortschrittszeile und mögliche Vorschläge. Daher kommen die Prozente, und das kostet je Agent ein paar zusätzliche Tokens.
- Die Restzeit ist eine Schätzung.

## Was noch dabei ist

- **Clawd über dem Eingabefeld**, übernommen aus [busy-clawd 1.3.3](https://github.com/samyin999/busy-clawd) von samyin999.

Hast du busy-clawd schon installiert, schalte es aus, sonst ist Clawd doppelt da.

Den Dateibaum, der bis Version 1.8.0 dabei war, gibt es hier nicht mehr. Wer ihn möchte, installiert [filetree](https://github.com/data-goblin/claude-code-filetree) von Kurt Buhler.

## Daran arbeiten

`claude plugin test .` führt die Tests des Plugins aus. In `tools` kommt nach `npm install` mit `npm run check` eine Prüfung an echten SQLite-Datenbanken dazu (ab Node 24), und `npm run coverage` misst, wie viel vom Code die Tests durchlaufen.

## Lizenz

MIT, siehe [LICENSE](LICENSE). Auch Clawd und einige Hilfsfunktionen aus filetree (`hooks/system.ts`) stehen unter der MIT-Lizenz, siehe [licenses](licenses). Die Töne sind aus „100 CC0 SFX“ von rubberduck geschnitten (OpenGameArt, CC0).
