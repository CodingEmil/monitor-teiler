# MonitorTeiler

**Teile deinen Ultrawide in Microsoft Teams im Format 16:9.** MonitorTeiler passt die Auflösung des geteilten Bildschirms automatisch an. Sobald du die Freigabe beendest, bekommst du deine volle Arbeitsfläche zurück.

[**MonitorTeiler für Windows herunterladen**](https://github.com/CodingEmil/monitor-teiler/releases/latest/download/MonitorTeiler.exe) · [Alle Downloads und Prüfsummen](https://github.com/CodingEmil/monitor-teiler/releases/latest) · [Was ist neu?](CHANGELOG.md)

![Ein Ultrawide mit 3440 × 1440 Pixeln wechselt für die Teams-Freigabe auf 2560 × 1440 im Format 16:9. Die Höhe bleibt gleich.](docs/images/ultrawide.svg)

**Windows x64 (Intel/AMD)** · Teams-Desktop-App auf Deutsch oder Englisch · Kein Installer und keine Administratorrechte erforderlich

## Was sehen die anderen?

Wenn du einen sehr breiten Desktop teilst, muss Teams das ganze Bild auf den Bildschirm der anderen Person einpassen. Auf einem 16:9-Laptop bleiben oben und unten oft schwarze Balken. Text und Tabellen werden entsprechend klein.

![Beispiel aus Sicht der Teilnehmenden. Links ist der Projektplan zwischen schwarzen Balken klein zu sehen. Rechts füllt die 16:9-Freigabe den verfügbaren Platz aus.](docs/images/vergleich.svg)

*Beispiel mit demselben Projektplan auf zwei gleich großen 16:9-Anzeigeflächen. Wie groß der Inhalt tatsächlich erscheint, hängt auch vom Teams-Layout und der Windows-Skalierung ab.*

MonitorTeiler ändert die **Windows-Auflösung auf deinem eigenen Monitor**. Auf dem Ultrawide im Beispiel bleibt die volle Höhe von 1440 Pixeln erhalten. Während du teilst, hast du 2560 statt 3440 Pixel in der Breite. Windows kann dabei Fenster neu anordnen.

## In drei Schritten zur ersten Freigabe

1. **Herunterladen und starten.** Speichere die [MonitorTeiler.exe](https://github.com/CodingEmil/monitor-teiler/releases/latest/download/MonitorTeiler.exe) in einem dauerhaften, beschreibbaren Ordner, etwa `%LOCALAPPDATA%\Programs\MonitorTeiler`. Starte sie per Doppelklick. Das Monitor-Symbol erscheint neben der Windows-Uhr, eventuell unter dem kleinen Pfeil.
2. **In Teams einen Bildschirm teilen.** Wähle im Teilen-Menü den ganzen Bildschirm aus. Die Automatik ist bei einer neuen Installation schon eingeschaltet. Auch bei mehreren Monitoren wählst du den Bildschirm nur in Teams aus.
3. **Den ersten Wechsel bestätigen.** Ist das Bild gut zu sehen, klicke innerhalb von **15 Sekunden** auf **Behalten**. Ohne Bestätigung stellt MonitorTeiler die vorherige Auflösung wieder her. Die Bestätigung gilt für diesen Monitor und Anzeigemodus.

<p align="center">
  <img src="docs/images/bestaetigen.png" width="448" alt="Bestätigungsdialog mit Countdown und den Schaltflächen Zurückstellen und Behalten">
</p>

**Tipp vor dem ersten Meeting:** Drücke <kbd>Strg</kbd> + <kbd>Alt</kbd> + <kbd>F9</kbd>, bestätige den Wechsel und drücke die Kombination erneut. So kannst du die Auflösung vorab ausprobieren. Einen manuell gestarteten Wechsel beendest du ebenfalls manuell.

## Was passiert bei zwei Monitoren?

Angenommen, du arbeitest an einem Ultrawide und daneben steht ein 16:9-Monitor. In der Standardeinstellung **Nur Seitenverhältnis anpassen** verhält sich die App so, wenn der Ultrawide 2560 × 1440 unterstützt.

| Was du in Teams teilst | Ultrawide | Zweiter Monitor |
| --- | --- | --- |
| Den ganzen Ultrawide | **2560 × 1440** | 2560 × 1440, unverändert |
| Den ganzen 16:9-Monitor | 3440 × 1440, unverändert | 2560 × 1440, unverändert |
| Ein einzelnes Fenster | 3440 × 1440, unverändert | 2560 × 1440, unverändert |
| Nach Ende der Freigabe | 3440 × 1440 | 2560 × 1440 |

## Deine Einstellungen

Ein **Linksklick auf das Monitor-Symbol** öffnet die Einstellungen. Links siehst du die Formate vor und während der Freigabe. Mit einem Rechtsklick öffnest du das Menü für den manuellen Wechsel und zum Beenden.

<p align="center">
  <img src="docs/images/einstellungen.png" width="788" alt="MonitorTeiler-Einstellungen mit Formatvorschau, Auswahl des Monitors, Hauptauflösung, beiden Freigabemodi, Teams-Automatik, Autostart und Updateprüfung">
</p>

### Welcher Modus passt zu dir?

- **Nur Seitenverhältnis anpassen** ist die Voreinstellung. Ein 16:9-Bildschirm behält seine Auflösung. Bei anderen Formaten wählt die App die höchste verfügbare 16:9-Auflösung des geteilten Monitors. Fehlt ein passender Modus, bleibt das Bild unverändert.
- **Feste Auflösung** eignet sich, wenn du zum Beispiel immer in **1920 × 1080** präsentieren möchtest. Der gewählte Wert gilt auch für 16:9-Monitore, sofern sie ihn unterstützen.

Unter **Hauptauflösung nach der Freigabe** kannst du für jeden Monitor die native Auflösung übernehmen oder eine eigene wählen. Wähle dazu oben den jeweiligen Monitor und speichere die Änderung. Diese Auswahl bestimmt auch den Monitor für den Hotkey. Die Teams-Automatik richtet sich weiterhin nach deiner Freigabe.

## Häufige Fragen

<details>
<summary><strong>Wie erkennt die App meinen geteilten Bildschirm?</strong></summary>

MonitorTeiler prüft alle 250 Millisekunden die Position und Größe des roten Teams-Freigaberahmens. Passt der Rahmen zu genau einem Monitor, kann die App direkt umschalten. Könnte auch ein bildschirmfüllendes Fenster gemeint sein, wartet sie auf die Freigabeart in der Teams-Leiste. Das kann einige Sekunden dauern. Beim Ende der Freigabe prüft die App kurz nach, ob Teams den Rahmen nur neu zeichnet.

Die Erkennung ist experimentell und hängt von der Teams-Version ab. Sie funktioniert mit der Desktop-App auf Deutsch oder Englisch. Für Teams im Browser kannst du den Hotkey verwenden.

</details>

<details>
<summary><strong>Was hilft bei einem gestreckten Bild oder einer verpassten Rückschaltung?</strong></summary>

Beim Wechsel kann der Monitor kurz schwarz werden. Falls das Bild danach gestreckt wirkt, wähle am Monitor oder im Grafiktreiber eine Skalierung, die das Seitenverhältnis beibehält. MonitorTeiler behält die Bildwiederholrate bei, soweit der gewählte Modus sie unterstützt.

Mit **Strg + Alt + F9** oder über das Tray-Menü kannst du einen aktiven Wechsel rückgängig machen. Auch **Beenden** stellt die Auflösung wieder her. Falls die App gewaltsam beendet wurde, wähle in den Windows-Anzeigeeinstellungen die gewünschte Auflösung.

</details>

<details>
<summary><strong>Welche Daten verwendet MonitorTeiler?</strong></summary>

Die Erkennung läuft lokal. MonitorTeiler erstellt keine Bildschirmaufnahmen und benötigt keinen Zugriff auf dein Teams-Konto. Die Einstellungen liegen unter `%LOCALAPPDATA%\MonitorTeiler\settings.json`. Die vorübergehende Auflösung wird nicht als Windows-Standard gespeichert.

</details>

<details>
<summary><strong>Wie funktionieren Autostart und Updates?</strong></summary>

**Mit Windows starten** ist bei der Release-EXE standardmäßig aktiviert. Entferne den Haken und speichere, um den Autostart für dein Benutzerkonto auszuschalten. Vor dem Löschen der EXE deaktiviere den Autostart und beende die App über das Tray-Menü.

Deine Version steht links unten im Fenster. **Nach Updates suchen** fragt das neueste stabile Release auf GitHub ab. Speichere vorher deine Änderungen und beende den Präsentationsmodus. Nach deiner Bestätigung lädt die App die neue EXE im Hintergrund herunter, prüft Dateigröße und SHA-256-Prüfsumme, ersetzt die bisherige Datei und startet neu. Gespeicherte Einstellungen bleiben erhalten.

Für den Wechsel von v0.1.0 beendest du die alte App und ersetzt die EXE einmalig von Hand.

</details>

## Für Entwickler

<details>
<summary><strong>Selbst bauen und testen</strong></summary>

Mit dem .NET 10 SDK kannst du die Logiktests ausführen und eine eigenständige Windows-x64-EXE erstellen.

```sh
dotnet run --project tests/MonitorTeiler.Tests -c Release
dotnet publish src/MonitorTeiler -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist/win-x64
```

Die Tests prüfen unter anderem Auflösungswahl, Seitenverhältnisse, Freigabewechsel und Updateprüfung. Teste unter Windows zusätzlich die automatische Rückstellung nach 15 Sekunden, den Hotkey, eine Bildschirmfreigabe und eine Fensterfreigabe mit deiner Teams-Version.

</details>

<details>
<summary><strong>Versionierung und Releases</strong></summary>

Die [Projektdatei](src/MonitorTeiler/MonitorTeiler.csproj) enthält die Version nach [Semantic Versioning](https://semver.org/lang/de/). Fehlerkorrekturen erhöhen die Patch-Version, neue Funktionen die Minor-Version. Bis 1.0 können Minor-Releases auch inkompatible Änderungen enthalten. Ab 1.0 erhöhen inkompatible Änderungen die Major-Version.

Für ein Release aktualisierst du die Projektversion und das [Änderungsprotokoll](CHANGELOG.md), führst Tests und Build aus und markierst denselben Commit mit `vX.Y.Z`. Hänge die Einzeldatei unter dem Namen `MonitorTeiler.exe` an das passende GitHub-Release. Die Updateprüfung überspringt Entwürfe und Vorabversionen.

</details>
